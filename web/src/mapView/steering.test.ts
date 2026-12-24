// @vitest-environment jsdom
import { beforeEach, describe, expect, it } from "vitest";
import type { View } from "./camera.ts";
import { steer } from "./steering.ts";

const start: View = { x: 0, y: 0, z: 0, distance: 1000, yaw: 0, pitch: 1 };
let canvas: HTMLCanvasElement;
let camera: View;
let touchpad: boolean;

beforeEach(() => {
  canvas = document.createElement("canvas");
  canvas.setPointerCapture = () => {};
  camera = start;
  touchpad = false;
  steer(canvas, {
    get camera() {
      return camera;
    },
    get touchpad() {
      return touchpad;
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

describe.each([
  ["the middle button of a mouse", 1, 2, false],
  ["the right button of a touchpad", 2, 1, true],
])("%s", (_, button, other, pad) => {
  beforeEach(() => {
    touchpad = pad;
  });

  it("pans: the ground follows the mouse", () => {
    const { x, y, yaw, pitch } = drag({ button });
    expect(x).toBeLessThan(0);
    expect(y).toBeLessThan(0);
    expect([yaw, pitch]).toEqual([0, 1]);
  });

  it("turns the view with Ctrl: the point looked at stays", () => {
    const { x, y, distance, yaw, pitch } = drag({ button, ctrlKey: true });
    expect([x, y, distance]).toEqual([0, 0, 1000]);
    expect(yaw).toBeLessThan(0);
    expect(pitch).toBeLessThan(1);
  });

  it("is the only one that does", () => {
    expect(drag({ button: other })).toBe(start);
    expect(drag({ button: 0 })).toBe(start);
  });

  it("does nothing more once it is let go", () => {
    const after = drag({ button });
    mouse("pointermove", { clientX: 500, clientY: 500 });
    expect(camera).toBe(after);
  });

  it("keeps what follows the mouse still meanwhile", () => {
    let moves = 0;
    const page = document.createElement("div");
    page.append(canvas);
    page.addEventListener("pointermove", () => moves++);

    drag({ button });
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

it("two fingers on a touchpad zoom as far as they go", () => {
  touchpad = true;
  const turn = (init: WheelEventInit) => canvas.dispatchEvent(new WheelEvent("wheel", init));
  for (let part = 0; part < 10; part++) turn({ deltaY: -10 });
  expect(camera.distance).toBeCloseTo(880);
  camera = start;
  // Spread to twice as far apart, which the browser tells as Ctrl with the wheel.
  turn({ deltaY: -100 * Math.log(2), ctrlKey: true });
  expect(camera.distance).toBeCloseTo(500, 0);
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
