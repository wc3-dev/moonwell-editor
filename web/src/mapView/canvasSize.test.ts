// @vitest-environment jsdom
import { expect, it, vi } from "vitest";
import { MapView } from "./mapView.ts";
import { ModelView } from "./modelView.ts";

const steers = {
  moved: () => {},
  lost: () => {},
  touchpad: () => false,
  flySpeed: () => 1000,
  setFlySpeed: () => {},
};
const host = { read: async () => null, changed: () => {}, ...steers };

it.each([
  ["map", () => new MapView(host)],
  ["model", () => new ModelView(host)],
])("the canvas of a %s has as many pixels as the screen has where it shows", (_, make) => {
  let tell = (_entries: object[]): void => {};
  vi.stubGlobal("devicePixelRatio", 1.5);
  vi.stubGlobal(
    "ResizeObserver",
    class {
      constructor(told: typeof tell) {
        tell = told;
      }
      observe() {}
      disconnect() {}
    },
  );
  const view = make();
  // As Chromium has it at 150 %: 268.67 of the page's pixels wide, which are 403 of the screen's.
  vi.spyOn(view.canvas, "clientWidth", "get").mockReturnValue(269);
  vi.spyOn(view.canvas, "clientHeight", "get").mockReturnValue(269);
  view.attach(document.createElement("div"));
  tell([{ devicePixelContentBoxSize: [{ inlineSize: 403, blockSize: 403 }] }]);
  expect([view.canvas.width, view.canvas.height]).toEqual([403, 403]);
});
