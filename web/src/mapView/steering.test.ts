// @vitest-environment jsdom
import { beforeEach, describe, expect, it } from "vitest";
import type { View } from "./camera.ts";
import { steer } from "./steering.ts";

const start: View = { x: 0, y: 0, z: 0, distance: 1000, yaw: 0, pitch: 1 };
let canvas: HTMLCanvasElement;
let camera: View;

beforeEach(() => {
  canvas = document.createElement("canvas");
  canvas.setPointerCapture = () => {};
  camera = start;
  steer(canvas, {
    get camera() {
      return camera;
    },
    edges: { left: -1000, bottom: -1000, right: 3000, top: 1000 },
    move: (to) => {
      camera = to;
    },
  });
});

const mouse = (type: string, init: MouseEventInit) =>
  canvas.dispatchEvent(new MouseEvent(type, { bubbles: true, cancelable: true, ...init }));
function drag(init: MouseEventInit): View {
  mouse("pointerdown", { button: 1, clientX: 100, clientY: 100, ...init });
  mouse("pointermove", { clientX: 140, clientY: 80 });
  mouse("pointerup", {});
  return camera;
}
function press(key: string, init: KeyboardEventInit = {}): boolean {
  const event = new KeyboardEvent("keydown", { key, code: key, cancelable: true, ...init });
  canvas.dispatchEvent(event);
  return event.defaultPrevented;
}

describe("the middle button", () => {
  it("orbits: the point looked at stays", () => {
    const { x, y, distance, yaw, pitch } = drag({});
    expect([x, y, distance]).toEqual([0, 0, 1000]);
    expect(yaw).toBeLessThan(0);
    expect(pitch).toBeLessThan(1);
  });

  it("pans with Shift: the ground follows the mouse", () => {
    const { x, y, yaw } = drag({ shiftKey: true });
    expect(x).toBeLessThan(0);
    expect(y).toBeLessThan(0);
    expect(yaw).toBe(0);
  });

  it("zooms with Ctrl: up is nearer", () => {
    expect(drag({ ctrlKey: true }).distance).toBeLessThan(1000);
  });

  it("does nothing more once it is let go", () => {
    const after = drag({});
    mouse("pointermove", { clientX: 500, clientY: 500 });
    expect(camera).toBe(after);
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

it("the wheel zooms, a notch at a time", () => {
  canvas.dispatchEvent(new WheelEvent("wheel", { deltaY: -100 }));
  expect(camera.distance).toBeCloseTo(880);
  canvas.dispatchEvent(new WheelEvent("wheel", { deltaY: 3 }));
  expect(camera.distance).toBeCloseTo(1000);
});

describe("a key", () => {
  it("pans, looks from a side, or frames the map", () => {
    press("ArrowRight");
    expect([camera.x, camera.y]).toEqual([100, 0]);
    press("7", { code: "Numpad7" });
    expect(camera.pitch).toBeCloseTo(Math.PI / 2);
    press("Home");
    expect([camera.x, camera.y]).toEqual([1000, 0]);
  });

  it("that moves nothing is left to the page", () => {
    expect(press("ArrowRight")).toBe(true);
    expect(press("ArrowRight", { altKey: true })).toBe(false);
    expect(press("g")).toBe(false);
  });
});
