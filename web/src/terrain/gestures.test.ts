// @vitest-environment jsdom
import { afterEach, beforeEach, expect, it } from "vitest";
import { settings } from "../settings/index.ts";
import { type Desk, openTerrain } from "./desk.svelte.testing.ts";
import { gestures } from "./gestures.ts";

let desk: Desk | undefined;
beforeEach(() => {
  settings.cameraControls = "touchpad";
});
afterEach(() => {
  desk?.stop();
  settings.cameraControls = "mouse";
});

it("sizes the brush with Shift and two fingers on a touchpad, by as much as a wheel does", async () => {
  desk = await openTerrain();
  const { editor, wheel } = desk;
  editor.use("ground");
  const { size } = editor.tools;
  expect([wheel(1, { shiftKey: true }), editor.tools.size]).toEqual([true, size + 1]);
  // A touchpad tells of many small ways, which are all for the brush.
  for (let part = 0; part < 10; part++) expect(wheel(0.1, { shiftKey: true })).toBe(true);
  expect(editor.tools.size).toBe(size + 2);
  // Two fingers that spread zoom, and with Select there is no brush.
  expect(wheel(1, { ctrlKey: true })).toBe(false);
  editor.use("select");
  expect(wheel(1, { shiftKey: true })).toBe(false);
});

it("lists nothing for a touchpad that is done with Ctrl and the wheel", () => {
  const withWheel = () => gestures().filter(({ how }) => /^Ctrl \+ wheel/i.test(how));
  expect(withWheel()).toEqual([]);
  settings.cameraControls = "mouse";
  expect(withWheel()).toHaveLength(3);
});
