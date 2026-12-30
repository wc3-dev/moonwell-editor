// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { eye, type View } from "./camera.ts";
import { type Steered, steer } from "./steering.ts";

const start: View = { x: 0, y: 0, z: 0, distance: 1000, yaw: 0, pitch: 1 };
let canvas: HTMLCanvasElement;
let camera: View;
let touchpad: boolean;
let aloft: boolean;
let locked: boolean;
let pivot: Steered["pivot"];
let flySpeed: number;
/** How the camera was moved: over the ground, or whatever it looks at. */
let how: string[];
let frames: FrameRequestCallback[];

beforeEach(() => {
  canvas = document.createElement("canvas");
  canvas.tabIndex = 0;
  canvas.setPointerCapture = () => {};
  document.body.append(canvas);
  camera = start;
  touchpad = false;
  aloft = false;
  locked = false;
  pivot = null;
  flySpeed = 1000;
  how = [];
  frames = [];
  vi.stubGlobal("requestAnimationFrame", (run: FrameRequestCallback) => frames.push(run));
  vi.stubGlobal("cancelAnimationFrame", () => {
    frames = [];
  });
  vi.spyOn(performance, "now").mockReturnValue(0);
  steer(canvas, {
    get camera() {
      return camera;
    },
    get touchpad() {
      return touchpad;
    },
    get aloft() {
      return aloft;
    },
    get pivot() {
      return pivot;
    },
    get locked() {
      return locked;
    },
    get flySpeed() {
      return flySpeed;
    },
    set flySpeed(speed) {
      flySpeed = speed;
    },
    move: (to) => {
      how.push("move");
      camera = to;
    },
    fly: (to) => {
      how.push("fly");
      camera = to;
    },
  });
});
afterEach(() => {
  mouse("pointerup", {});
  canvas.remove();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

const mouse = (type: string, init: MouseEventInit) =>
  canvas.dispatchEvent(new MouseEvent(type, { bubbles: true, cancelable: true, ...init }));
function drag(init: MouseEventInit): View {
  const { button = 1 } = init;
  mouse("pointerdown", { button, clientX: 100, clientY: 100, ...init });
  mouse("pointermove", { clientX: 140, clientY: 80, buttons: button === 1 ? 4 : 1 });
  mouse("pointerup", {});
  return camera;
}
function press(key: string, init: KeyboardEventInit = {}, type = "keydown"): boolean {
  const event = new KeyboardEvent(type, {
    key,
    code: key,
    bubbles: true,
    cancelable: true,
    ...init,
  });
  canvas.dispatchEvent(event);
  return event.defaultPrevented;
}
/** Draws a frame so many milliseconds after the start. */
function frame(now: number): void {
  const [run] = frames.splice(0);
  run?.(now);
}

describe("the middle button", () => {
  it("pans: the ground follows the mouse, with Ctrl too", () => {
    for (const ctrlKey of [false, true]) {
      camera = start;
      const { x, y, yaw, pitch } = drag({ ctrlKey });
      expect(x).toBeLessThan(0);
      expect(y).toBeLessThan(0);
      expect([yaw, pitch]).toEqual([0, 1]);
    }
    expect(how).toEqual(["move", "move"]);
  });

  it("keeps the height of a view that looks at no ground", () => {
    aloft = true;
    drag({});
    expect(how).toEqual(["fly"]);
  });

  it("does nothing more once it is let go", () => {
    const after = drag({});
    mouse("pointermove", { clientX: 500, clientY: 500 });
    expect(camera).toBe(after);
  });

  it("ends a drag of the view once its button is up, whoever was told", () => {
    // The canvas was out of the page when the button was let go, or the right one was pressed before that.
    for (const buttons of [0, 2]) {
      for (const init of [{ button: 1 }, { button: 0, altKey: true }]) {
        mouse("pointerdown", { clientX: 100, clientY: 100, ...init });
        mouse("pointermove", { clientX: 140, clientY: 80, buttons });
        mouse("pointermove", { clientX: 180, clientY: 80, buttons: 5 });
        expect(camera).toBe(start);
      }
    }
  });

  it("goes over the ground while the camera is locked, also from a look at a point in the air", () => {
    [aloft, locked] = [true, true];
    drag({});
    canvas.dispatchEvent(new WheelEvent("wheel", { deltaY: -100 }));
    press("ArrowRight");
    expect(how).toEqual(["move", "move", "move"]);
  });

  it("keeps what follows the mouse still meanwhile", () => {
    let moves = 0;
    const page = document.createElement("div");
    page.append(canvas);
    page.addEventListener("pointermove", () => moves++);

    drag({});
    expect(moves).toBe(0);
    mouse("pointermove", {});
    expect(moves).toBe(1);
  });
});

describe("the left button", () => {
  it("is the tool's", () => {
    let presses = 0;
    const page = document.createElement("div");
    page.append(canvas);
    page.addEventListener("pointerdown", () => presses++);
    expect(drag({ button: 0 })).toBe(start);
    expect(presses).toBe(1);
    drag({ button: 0, altKey: true });
    expect(presses).toBe(1);
  });

  it("turns the view with Alt round what it looks at", () => {
    const { x, y, z, distance, yaw, pitch } = drag({ button: 0, altKey: true });
    for (const at of [x, y, z]) expect(at).toBeCloseTo(0, 6);
    expect(distance).toBe(1000);
    expect(yaw).toBeGreaterThan(0);
    expect(pitch).toBeLessThan(1);
    expect(how).toEqual(["move"]);
  });

  it("turns it round what is chosen", () => {
    pivot = [400, 0, 0];
    const { x } = drag({ button: 0, altKey: true });
    expect(x).not.toBeCloseTo(0, 1);
    expect(how).toEqual(["fly"]);
  });
});

describe("the right button", () => {
  const down = (init: MouseEventInit = {}) =>
    mouse("pointerdown", { button: 2, buttons: 2, clientX: 100, clientY: 100, ...init });
  const move = (clientX: number, clientY: number, buttons = 2) =>
    mouse("pointermove", { clientX, clientY, buttons });
  const at = (view: View) => [...eye(view)].map((each) => expect.closeTo(each, 2));

  it("looks around from where the camera is, until it is let go", () => {
    down();
    move(140, 80);
    expect([...eye(camera)]).toEqual(at(start));
    expect(camera.yaw).toBeGreaterThan(0);
    expect(camera.pitch).toBeLessThan(1);
    mouse("pointerup", {});
    const after = camera;
    move(500, 500);
    expect(camera).toBe(after);
  });

  it("does nothing as a click, and leaves a press with Ctrl to the menu", () => {
    down();
    move(101, 101);
    mouse("pointerup", {});
    down({ ctrlKey: true });
    move(400, 400);
    expect(camera).toBe(start);
  });

  it("flies with W, A, S, D, Space and C, wherever those letters are on the keyboard", () => {
    down();
    press("z", { code: "KeyW" });
    frame(100);
    const [x = 0, y = 0, z = 0] = eye(start);
    const ahead = eye(camera);
    // A tenth of a second at 1000 a second.
    expect(Math.hypot((ahead[0] ?? 0) - x, (ahead[1] ?? 0) - y, (ahead[2] ?? 0) - z)).toBeCloseTo(
      100,
      1,
    );
    press("z", { code: "KeyW" }, "keyup");
    camera = start;
    press(" ", { code: "Space" });
    frame(200);
    expect(eye(camera)[2]).toBeGreaterThan(z);
    expect([camera.x, camera.y]).toEqual([0, 0]);
    press(" ", { code: "Space" }, "keyup");
    camera = start;
    press("j", { code: "KeyC" });
    frame(300);
    expect(eye(camera)[2]).toBeLessThan(z);
    press("j", { code: "KeyC" }, "keyup");
    const after = camera;
    // The tools' keys do not fly it.
    press("q", { code: "KeyQ" });
    press("e", { code: "KeyE" });
    frame(400);
    expect(camera).toBe(after);
  });

  it("flies faster with Shift, and as fast at a slant", () => {
    const far = (keys: string[], shiftKey = false) => {
      camera = start;
      down();
      for (const code of keys) press(code, { code, shiftKey });
      frame(100);
      mouse("pointerup", {});
      const [x = 0, y = 0, z = 0] = eye(start);
      const [toX = 0, toY = 0, toZ = 0] = eye(camera);
      return Math.hypot(toX - x, toY - y, toZ - z);
    };
    expect(far(["KeyD"], true)).toBeCloseTo(300, 1);
    camera = { ...start, pitch: 0 };
    expect(far(["KeyD", "Space"])).toBeCloseTo(100, 1);
    expect(far(["KeyD", "KeyA"])).toBe(0);
  });

  it("only goes over the ground while the camera is locked, and nothing turns it", () => {
    locked = true;
    pivot = [400, 0, 0];
    expect(drag({ button: 0, altKey: true })).toBe(start);
    down();
    move(140, 80);
    press(" ", { code: "Space" });
    frame(100);
    expect(camera).toEqual(start);
    press("w", { code: "KeyW" });
    frame(200);
    // As fast as elsewhere: a tenth of a second at 1000 a second.
    expect(camera).toEqual({ ...start, y: expect.closeTo(100) });
    expect(how).not.toContain("fly");
  });

  it("has its own keys until it is let go, and leaves the others to the commands", () => {
    const got: string[] = [];
    const hears = ({ key }: KeyboardEvent) => got.push(key);
    window.addEventListener("keydown", hears);
    down();
    for (const code of ["KeyW", "KeyA", "KeyS", "KeyD", "Space", "KeyC"]) {
      expect(press(code, { code })).toBe(true);
      press(code, { code }, "keyup");
    }
    press("Shift", { shiftKey: true });
    expect(got).toEqual([]);
    press("q", { code: "KeyQ" });
    press("Delete");
    // With Ctrl one of its own is a command's too, but not while it flies.
    press("s", { code: "KeyS", ctrlKey: true });
    press("w", { code: "KeyW" });
    press("w", { code: "KeyW", ctrlKey: true, repeat: true });
    expect(got).toEqual(["q", "Delete", "s"]);
    press("w", { code: "KeyW" }, "keyup");
    mouse("pointerup", {});
    press("w", { code: "KeyW" });
    expect(got).toEqual(["q", "Delete", "s", "w"]);
    window.removeEventListener("keydown", hears);
  });

  it("goes on while a command runs", () => {
    down();
    press("w", { code: "KeyW" });
    frame(100);
    const { y } = camera;
    press("q", { code: "KeyQ" });
    frame(200);
    expect(camera.y).toBeGreaterThan(y);
    mouse("pointerup", {});
  });

  it("gives a key without Shift, by which it flies faster, when no command has it with that", () => {
    const got: string[] = [];
    const hears = (event: KeyboardEvent) => {
      got.push(`${event.shiftKey ? "Shift+" : ""}${event.code}`);
      if (event.code === "KeyH") event.preventDefault();
    };
    window.addEventListener("keydown", hears);
    down();
    press("W", { code: "KeyW", shiftKey: true });
    press("H", { code: "KeyH", shiftKey: true });
    press("!", { code: "Digit1", shiftKey: true });
    expect(got).toEqual(["Shift+KeyH", "Shift+Digit1", "Digit1"]);
    const [x = 0, y = 0, z = 0] = eye(start);
    frame(100);
    const [toX = 0, toY = 0, toZ = 0] = eye(camera);
    expect(Math.hypot(toX - x, toY - y, toZ - z)).toBeCloseTo(300, 1);
    mouse("pointerup", {});
    press("!", { code: "Digit1", shiftKey: true });
    expect(got.slice(3)).toEqual(["Shift+Digit1"]);
    window.removeEventListener("keydown", hears);
  });

  it("keeps a key that is held longer than the button from the commands, until it is let go", () => {
    const got: string[] = [];
    const hears = ({ key }: KeyboardEvent) => got.push(key);
    window.addEventListener("keydown", hears);
    down();
    press("w", { code: "KeyW" });
    press("c", { code: "KeyC" });
    mouse("pointerup", {});
    // The keyboard goes on repeating a key that is held.
    expect(press("w", { code: "KeyW", repeat: true })).toBe(true);
    expect(press("c", { code: "KeyC", repeat: true })).toBe(true);
    const { y } = camera;
    expect([got, y]).toEqual([[], start.y]);
    press("w", { code: "KeyW" }, "keyup");
    press("w", { code: "KeyW" });
    // The window was not told that it was let go.
    press("c", { code: "KeyC" });
    press("c", { code: "KeyC", repeat: true });
    window.removeEventListener("keydown", hears);
    expect(got).toEqual(["w", "c", "c"]);
  });

  it("has the wheel set how fast it flies", () => {
    down();
    canvas.dispatchEvent(new WheelEvent("wheel", { deltaY: -100 }));
    expect([flySpeed, camera]).toEqual([1200, start]);
    for (let notch = 0; notch < 100; notch++)
      canvas.dispatchEvent(new WheelEvent("wheel", { deltaY: 100 }));
    expect(flySpeed).toBe(50);
  });

  it("ends when the focus goes elsewhere, with Esc, or when only another button is down", () => {
    const box = document.createElement("input");
    document.body.append(box);
    const ends = [
      () => window.dispatchEvent(new Event("blur")),
      // What a command opened.
      () => box.focus(),
      // The canvas may be out of the page.
      () => window.dispatchEvent(new Event("pointerup")),
      () => press("Escape"),
      () => move(100, 100, 1),
    ];
    for (const end of ends) {
      camera = start;
      down();
      end();
      move(400, 400);
      expect(camera).toBe(start);
      mouse("pointerup", {});
    }
    box.remove();
  });
});

describe("the wheel", () => {
  const turn = (init: WheelEventInit) => canvas.dispatchEvent(new WheelEvent("wheel", init));

  it("zooms, a notch at a time", () => {
    turn({ deltaY: -100 });
    expect(camera.distance).toBeCloseTo(880);
    turn({ deltaY: 100 });
    expect(camera.distance).toBeCloseTo(1000);
    // At another scale of the page, and by a setting of Windows, a notch is another way.
    canvas.dispatchEvent(
      Object.assign(new WheelEvent("wheel", { deltaY: -200 }), { wheelDeltaY: 120 }),
    );
    expect(camera.distance).toBeCloseTo(880);
  });

  it("zooms no further when a notch is told in parts", () => {
    for (let part = 0; part < 8; part++) turn({ deltaY: -12.5 });
    expect(camera.distance).toBeCloseTo(880);
  });

  it("goes on through a point in the air", () => {
    aloft = true;
    turn({ deltaY: -100 });
    expect([camera.distance, how]).toEqual([1000, ["fly"]]);
    expect(eye(camera)[2]).toBeLessThan(eye(start)[2] ?? 0);
  });

  it("is two fingers on a touchpad: they pan, and zoom as far as they spread", () => {
    touchpad = true;
    turn({ deltaX: 30, deltaY: 50 });
    expect(camera.x).toBeGreaterThan(0);
    expect(camera.y).toBeLessThan(0);
    expect(camera.distance).toBe(1000);
    camera = start;
    // To twice as far apart, which the browser tells as Ctrl with the wheel.
    turn({ deltaY: -100 * Math.log(2), ctrlKey: true });
    expect(camera.distance).toBeCloseTo(500, 0);
  });
});

describe("a key", () => {
  it("pans, or looks from a side", () => {
    press("ArrowRight");
    expect([camera.x, camera.y]).toEqual([100, 0]);
    press("7", { code: "Numpad7" });
    expect(camera.pitch).toBeCloseTo(Math.PI / 2);
  });

  it("that moves nothing is left to the page", () => {
    expect(press("ArrowRight")).toBe(true);
    expect(press("ArrowRight", { altKey: true })).toBe(false);
    expect(press("g")).toBe(false);
    expect(press("Home")).toBe(false);
  });
});
