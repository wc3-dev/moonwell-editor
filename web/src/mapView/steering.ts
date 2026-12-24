/**
 * How the mouse and the keys move the camera. A drag with the middle button pans, and with Ctrl it turns the view; for a
 * touchpad, which has no middle button, the right one does (mdlsvensson, 2026-12-24). The wheel zooms. The arrows pan, and the
 * other keys are Blender's: the numpad's are `numpadView`'s, and Home frames the map.
 */
import type { MapRect } from "../bridge/index.ts";
import { framed, numpadView, orbited, panned, unitsPerPixel, type View, zoomed } from "./camera.ts";

/** What the mouse and the keys move. */
export type Steered = {
  readonly camera: View;
  /** The map's edges; null while there is none. */
  readonly edges: MapRect | null;
  /** Whether it is moved as with a touchpad. */
  readonly touchpad: boolean;
  move(to: View): void;
};

/** An arrow's way over the ground: to the right, ahead. */
const arrows: Record<string, [number, number]> = {
  ArrowLeft: [-1, 0],
  ArrowRight: [1, 0],
  ArrowUp: [0, 1],
  ArrowDown: [0, -1],
};

/** Where a key moves the camera; null for a key that does not. */
function keyed(event: KeyboardEvent, { camera, edges }: Steered): View | null {
  const arrow = arrows[event.key];
  if (arrow && !event.ctrlKey && !event.altKey) {
    const by = camera.distance * 0.1;
    return panned(camera, arrow[0] * by, arrow[1] * by);
  }
  if (event.code === "Home") return edges && framed(camera, edges);
  return numpadView(camera, event.code, event.ctrlKey);
}

/**
 * How many steps nearer the wheel brings the camera: one for a notch of a mouse's. A touchpad tells two fingers that slide in
 * many small parts, a hundred to a step, and two that spread as Ctrl with the wheel, where the map grows as they do.
 */
function stepsOf({ deltaY, ctrlKey }: WheelEvent, touchpad: boolean): number {
  if (!touchpad) return -Math.sign(deltaY);
  return -deltaY / (ctrlKey ? 12.8 : 100);
}

/** Lets the mouse and the keys on a canvas move the camera. */
export function steer(canvas: HTMLCanvasElement, steered: Steered): void {
  let drag: { turns: boolean; x: number; y: number } | null = null;
  const letGo = () => {
    drag = null;
  };

  canvas.addEventListener("pointerdown", (event) => {
    if (event.button !== (steered.touchpad ? 2 : 1)) return;
    event.preventDefault();
    canvas.setPointerCapture(event.pointerId);
    drag = { turns: event.ctrlKey, x: event.clientX, y: event.clientY };
  });
  canvas.addEventListener("pointermove", (event) => {
    if (!drag) return;
    // Nothing else follows the mouse meanwhile.
    event.stopPropagation();
    const { camera } = steered;
    const [dx, dy] = [event.clientX - drag.x, event.clientY - drag.y];
    drag = { ...drag, x: event.clientX, y: event.clientY };
    if (drag.turns) steered.move(orbited(camera, dx, dy));
    else {
      const each = unitsPerPixel(camera, canvas.clientHeight);
      steered.move(panned(camera, -dx * each, dy * each));
    }
  });
  for (const end of ["pointerup", "pointercancel", "lostpointercapture"] as const)
    canvas.addEventListener(end, letGo);
  canvas.addEventListener(
    "wheel",
    (event) => {
      event.preventDefault();
      steered.move(zoomed(steered.camera, stepsOf(event, steered.touchpad)));
    },
    { passive: false },
  );
  canvas.addEventListener("keydown", (event) => {
    const to = keyed(event, steered);
    if (!to) return;
    event.preventDefault();
    steered.move(to);
  });
}
