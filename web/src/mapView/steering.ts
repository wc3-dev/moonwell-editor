/**
 * How the mouse and the keys move the camera, as in the editors of today's engines (mdlsvensson, 2026-12-27). While the right
 * button is held the user looks around with the mouse and flies with WASD, up with Space and down with C, faster with Shift, and
 * the wheel sets how fast; every other key does what it does elsewhere. A drag with the middle button pans, one with the left button and Alt turns the view round what is
 * chosen, and the wheel zooms. On a touchpad, which has no wheel, two fingers pan and spread to zoom. The arrows pan, and the number
 * pad's keys are Blender's (`numpadView`).
 */
import {
  advanced,
  flown,
  looked,
  numpadView,
  orbited,
  panned,
  unitsPerPixel,
  type View,
  type Way,
  zoomed,
} from "./camera.ts";
import { notchesOf } from "./wheel.ts";

/** What the mouse and the keys move. */
export type Steered = {
  readonly camera: View;
  /** Whether it looks at a point in the air, and not at the ground. */
  readonly aloft: boolean;
  /** What a drag turns it round; null for what it looks at. */
  readonly pivot: readonly [x: number, y: number, z: number] | null;
  /** Whether it is moved as with a touchpad. */
  readonly touchpad: boolean;
  /** Whether it keeps its distance and angles, and only goes over the ground. */
  readonly locked: boolean;
  /** How fast it flies, in the map's units a second. */
  flySpeed: number;
  /** Has it look at the ground at a point. */
  move(to: View): void;
  /** Has it be somewhere, whatever it looks at. */
  fly(to: View): void;
};

/** An arrow's way over the ground: to the right, ahead. */
const arrows: Record<string, [number, number]> = {
  ArrowLeft: [-1, 0],
  ArrowRight: [1, 0],
  ArrowUp: [0, 1],
  ArrowDown: [0, -1],
};

/** Where a key moves the camera; null for a key that does not. */
function keyed(event: KeyboardEvent, { camera }: Steered): View | null {
  const arrow = arrows[event.key];
  if (arrow && !event.ctrlKey && !event.altKey) {
    const by = camera.distance * 0.1;
    return panned(camera, arrow[0] * by, arrow[1] * by);
  }
  return numpadView(camera, event.code, event.ctrlKey);
}

/**
 * The keys that fly the camera, by where they are on the keyboard: they are together on one of any language. None of them is a
 * tool's (mdlsvensson, 2026-12-30).
 */
const flights: Record<string, Partial<Way>> = {
  KeyW: { ahead: 1 },
  KeyS: { ahead: -1 },
  KeyD: { right: 1 },
  KeyA: { right: -1 },
  Space: { up: 1 },
  KeyC: { up: -1 },
};

/** How many times as fast the camera flies with Shift. */
const hurry = 3;
/** How much faster a notch of the wheel makes it, and how slow and how fast it goes. */
const [quicker, slowest, fastest] = [1.2, 50, 50_000];
/** The longest a frame counts for, in milliseconds: after a wait the camera does not leap. */
const longestFrame = 100;
/** How far the mouse goes before its pointer is taken away, in pixels: not for a click. */
const slip = 3;

/** The camera flies: from the press of the right button until it is let go. */
class Flight {
  readonly #canvas: HTMLCanvasElement;
  readonly #steered: Steered;
  readonly #ended: () => void;
  readonly #held = new Set<string>();
  /** Every key of the flight's that is down, by its place. */
  readonly #down = new Set<string>();
  readonly #stop = new AbortController();
  #hurries = false;
  #frame = 0;
  #last = 0;
  #at: { x: number; y: number };
  #gone = 0;

  constructor(
    canvas: HTMLCanvasElement,
    steered: Steered,
    { clientX, clientY }: MouseEvent,
    ended: () => void,
  ) {
    this.#canvas = canvas;
    this.#steered = steered;
    this.#ended = ended;
    this.#at = { x: clientX, y: clientY };
    const { signal } = this.#stop;
    window.addEventListener("keydown", this.#key, { capture: true, signal });
    window.addEventListener("keyup", this.#key, { capture: true, signal });
    window.addEventListener("keydown", this.#rest, { signal });
    window.addEventListener("blur", this.end, { signal });
    // A command can open what is typed in, or take the canvas out of the page, which then hears nothing of the button.
    window.addEventListener("focusin", ({ target }) => target !== canvas && this.end(), { signal });
    window.addEventListener("pointerup", this.end, { capture: true, signal });
    document.addEventListener(
      "pointerlockchange",
      () => {
        // Esc gives the pointer back.
        if (document.pointerLockElement !== canvas) this.end();
      },
      { signal },
    );
  }

  /** The mouse moved: the user looks around. */
  look(event: MouseEvent): void {
    const taken = document.pointerLockElement === this.#canvas;
    const { clientX: x, clientY: y } = event;
    const [dx, dy] = taken ? [event.movementX, event.movementY] : [x - this.#at.x, y - this.#at.y];
    this.#at = { x, y };
    this.#gone += Math.hypot(dx, dy);
    if (this.#gone <= slip || this.#steered.locked) return;
    // Without its pointer the mouse goes on past the edge of the screen. Not every browser lets it.
    if (!taken && this.#gone - Math.hypot(dx, dy) <= slip) void this.#lock();
    this.#steered.fly(looked(this.#steered.camera, dx, dy));
  }

  async #lock(): Promise<void> {
    try {
      await this.#canvas.requestPointerLock?.();
    } catch {
      return;
    }
    // The button was let go meanwhile.
    if (this.#stop.signal.aborted) this.#unlock();
  }

  /** The wheel turned: it goes faster, or slower. */
  hasten(steps: number): void {
    const speed = this.#steered.flySpeed * quicker ** steps;
    this.#steered.flySpeed = Math.min(Math.max(speed, slowest), fastest);
  }

  /** Whether a key is the flight's, wherever the focus is. With Ctrl or Alt it is a command's, unless it flies already. */
  #isOwn({ altKey, code, ctrlKey, key }: KeyboardEvent): boolean {
    if (key === "Shift" || key === "Escape" || this.#held.has(code)) return true;
    return flights[code] !== undefined && !ctrlKey && !altKey;
  }

  readonly #key = (event: KeyboardEvent): void => {
    this.#hurries = event.shiftKey;
    if (!this.#isOwn(event)) return;
    event.preventDefault();
    event.stopPropagation();
    if (event.type === "keyup") this.#down.delete(event.code);
    else this.#down.add(event.code);
    if (event.key === "Escape") this.end();
    if (!flights[event.code]) return;
    if (event.type === "keyup") this.#held.delete(event.code);
    else this.#held.add(event.code);
    if (this.#held.size === 0 || this.#frame) return;
    this.#last = performance.now();
    this.#frame = requestAnimationFrame(this.#go);
  };

  /**
   * A key that no command took. The browser has no use for it either, such as Tab. Shift is there for the flight, so with it the key
   * can be meant alone.
   */
  readonly #rest = (event: KeyboardEvent): void => {
    if (event.defaultPrevented) return;
    event.preventDefault();
    const { altKey, code, ctrlKey, key, repeat, shiftKey, target } = event;
    if (!shiftKey || ctrlKey || altKey) return;
    const alone = { key, code, repeat, bubbles: true, cancelable: true };
    target?.dispatchEvent(new KeyboardEvent("keydown", alone));
    this.#hurries = true;
  };

  readonly #go = (now: number): void => {
    this.#frame = 0;
    if (this.#held.size === 0) return;
    const way = { right: 0, ahead: 0, up: 0 };
    for (const code of this.#held) {
      const { right = 0, ahead = 0, up = 0 } = flights[code] ?? {};
      way.right += right;
      way.ahead += ahead;
      way.up += up;
    }
    const passed = Math.min(Math.max(now - this.#last, 0), longestFrame) / 1000;
    this.#last = now;
    const { camera, flySpeed, locked } = this.#steered;
    if (locked) way.up = 0;
    const far = Math.hypot(way.right, way.ahead, way.up);
    const by = far === 0 ? 0 : (flySpeed * (this.#hurries ? hurry : 1) * passed) / far;
    if (by > 0) {
      const { right, ahead, up } = way;
      if (locked) this.#steered.move(panned(camera, right * by, ahead * by));
      else this.#steered.fly(flown(camera, { right: right * by, ahead: ahead * by, up: up * by }));
    }
    this.#frame = requestAnimationFrame(this.#go);
  };

  readonly end = (): void => {
    if (this.#stop.signal.aborted) return;
    this.#stop.abort();
    takeRepeats(this.#down);
    cancelAnimationFrame(this.#frame);
    this.#unlock();
    this.#ended();
  };

  #unlock(): void {
    if (document.pointerLockElement === this.#canvas) document.exitPointerLock();
  }
}

/**
 * Keeps keys that are still down from the commands until they are let go: a key that is held is pressed again and again, and what
 * it was pressed for is over.
 */
function takeRepeats(down: Set<string>): void {
  if (down.size === 0) return;
  const done = new AbortController();
  const hears = (event: KeyboardEvent) => {
    if (!down.has(event.code)) return;
    if (event.type === "keydown" && event.repeat) {
      event.preventDefault();
      event.stopPropagation();
      return;
    }
    down.delete(event.code);
    if (down.size === 0) done.abort();
  };
  const how = { capture: true, signal: done.signal };
  window.addEventListener("keydown", hears, how);
  window.addEventListener("keyup", hears, how);
}

/** What a drag does with the view: with the middle button, or with the left one and Alt. */
type Drag = {
  turns: boolean;
  /** Its button, as `MouseEvent.buttons` has it. */
  held: number;
  x: number;
  y: number;
};

const dragOf = ({ button, altKey, clientX: x, clientY: y }: MouseEvent): Drag | null => {
  if (button === 1) return { turns: false, held: 4, x, y };
  return button === 0 && altKey ? { turns: true, held: 1, x, y } : null;
};

/** Lets the mouse and the keys on a canvas move the camera. */
export function steer(canvas: HTMLCanvasElement, steered: Steered): void {
  let drag: Drag | null = null;
  let flight: Flight | null = null;
  // A view that looks at no ground stays as high as it is, unless it is locked: that ends with the first move.
  const flies = () => steered.aloft && !steered.locked;
  const go = (to: View) => (flies() ? steered.fly(to) : steered.move(to));
  const zoom = (steps: number) => {
    const { camera } = steered;
    if (flies()) steered.fly(advanced(camera, steps));
    else steered.move(zoomed(camera, steps));
  };
  const pan = (dx: number, dy: number) => {
    const each = unitsPerPixel(steered.camera, canvas.clientHeight);
    go(panned(steered.camera, -dx * each, dy * each));
  };

  canvas.addEventListener("pointerdown", (event) => {
    if (drag || flight) return;
    drag = dragOf(event);
    // With Ctrl it is for the menu.
    if (event.button === 2 && !event.ctrlKey) {
      canvas.focus({ preventScroll: true });
      flight = new Flight(canvas, steered, event, () => {
        flight = null;
      });
    }
    if (!drag && !flight) return;
    // It is not for the tool in hand.
    event.stopPropagation();
    if (drag) event.preventDefault();
    canvas.setPointerCapture(event.pointerId);
  });
  canvas.addEventListener("pointermove", (event) => {
    if (!drag && !flight) return;
    // Nothing else follows the mouse meanwhile.
    event.stopPropagation();
    // Another button is down still: the browser only says that the last one is up. And it says so elsewhere while the canvas is
    // out of the page.
    if (flight && !(event.buttons & 2)) flight.end();
    if (drag && !(event.buttons & drag.held)) drag = null;
    flight?.look(event);
    if (!drag) return;
    const [dx, dy] = [event.clientX - drag.x, event.clientY - drag.y];
    drag = { ...drag, x: event.clientX, y: event.clientY };
    if (!drag.turns) pan(dx, dy);
    else if (!steered.locked) {
      const { camera, pivot } = steered;
      if (pivot) steered.fly(orbited(camera, dx, dy, pivot));
      else go(orbited(camera, dx, dy));
    }
  });
  for (const end of ["pointerup", "pointercancel", "lostpointercapture"] as const) {
    canvas.addEventListener(end, () => {
      drag = null;
      // The browser takes the capture away as it takes the pointer.
      if (end !== "lostpointercapture" || document.pointerLockElement !== canvas) flight?.end();
    });
  }
  canvas.addEventListener(
    "wheel",
    (event) => {
      event.preventDefault();
      const { deltaX, deltaY } = event;
      if (flight) flight.hasten(notchesOf(event));
      else if (!steered.touchpad) zoom(notchesOf(event));
      // A touchpad tells two fingers that spread as Ctrl with the wheel, in many small parts, and the map grows as they do.
      else if (event.ctrlKey) zoom(-deltaY / 12.8);
      else pan(-deltaX, -deltaY);
    },
    { passive: false },
  );
  canvas.addEventListener("keydown", (event) => {
    const to = keyed(event, steered);
    if (!to) return;
    event.preventDefault();
    go(to);
  });
}
