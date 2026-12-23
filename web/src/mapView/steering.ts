/**
 * How the mouse and the keys move the camera, as Blender's do: a middle drag orbits, with Shift it pans and with Ctrl it
 * zooms; the wheel zooms; the numpad's keys are `numpadView`'s; Home frames the map. The arrows pan.
 */
import type { MapRect } from "../bridge/index.ts";
import { framed, numpadView, orbited, panned, unitsPerPixel, type View, zoomed } from "./camera.ts";

/** What the mouse and the keys move. */
export type Steered = {
  readonly camera: View;
  /** The map's edges; null while there is none. */
  readonly edges: MapRect | null;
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

/** Lets the mouse and the keys on a canvas move the camera. */
export function steer(canvas: HTMLCanvasElement, steered: Steered): void {
  let drag: { does: "orbit" | "pan" | "zoom"; x: number; y: number } | null = null;
  const letGo = () => {
    drag = null;
  };

  canvas.addEventListener("pointerdown", (event) => {
    if (event.button !== 1) return;
    event.preventDefault();
    canvas.setPointerCapture(event.pointerId);
    const does = event.shiftKey ? "pan" : event.ctrlKey ? "zoom" : "orbit";
    drag = { does, x: event.clientX, y: event.clientY };
  });
  canvas.addEventListener("pointermove", (event) => {
    if (!drag) return;
    // Nothing else follows the mouse meanwhile.
    event.stopPropagation();
    const { camera } = steered;
    const [dx, dy] = [event.clientX - drag.x, event.clientY - drag.y];
    drag = { ...drag, x: event.clientX, y: event.clientY };
    if (drag.does === "orbit") {
      steered.move(orbited(camera, dx, dy));
    } else if (drag.does === "zoom") {
      steered.move(zoomed(camera, -dy / 40));
    } else {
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
      steered.move(zoomed(steered.camera, -Math.sign(event.deltaY)));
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
