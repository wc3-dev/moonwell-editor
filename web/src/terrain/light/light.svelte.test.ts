// @vitest-environment jsdom
import { cleanup, fireEvent, screen, waitFor, within } from "@testing-library/svelte";
import { flushSync } from "svelte";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import {
  type LightQuality,
  type LightsView,
  type LightView,
  type SetLightPointArgs,
  systemDialogOpen,
} from "../../bridge/index.ts";
import { answered, refused } from "../../bridge/testing.ts";
import { commandsOf } from "../commands.ts";
import { areas, type Desk, type Given, openTerrain, showAreas } from "../desk.svelte.testing.ts";

let desk: Desk;
beforeEach(() => {
  // jsdom has no mouse to hold.
  let holder: Element | null = null;
  Element.prototype.setPointerCapture = function (this: Element) {
    holder = this;
  };
  Element.prototype.hasPointerCapture = function (this: Element) {
    return this === holder;
  };
  // Every line is 240 pixels wide, 10 an hour, and 100 high.
  vi.spyOn(Element.prototype, "getBoundingClientRect").mockReturnValue({
    ...{ left: 0, top: 0, width: 240, height: 100, right: 240, bottom: 100, x: 0, y: 0 },
    toJSON: () => "",
  });
});
afterEach(() => {
  cleanup();
  desk.stop();
  vi.restoreAllMocks();
  vi.unstubAllGlobals();
});

const alone = (quality: LightQuality, value: number[]) => ({
  quality,
  points: [{ hour: 0, value }],
  line: null,
});
/** A light whose colour goes from blue to red and back, and that is strongest at noon. */
const light = (own: boolean): LightView => ({
  own,
  problem: "",
  lamps: [
    {
      name: "Sun",
      values: [
        {
          quality: "color",
          points: [
            { hour: 0, value: [0, 0, 1] },
            { hour: 18, value: [1, 0, 0] },
            { hour: 24, value: [0, 0, 1] },
          ],
          line: null,
        },
        {
          quality: "intensity",
          points: [
            { hour: 0, value: [0.5] },
            { hour: 12, value: [1] },
          ],
          line: null,
        },
        alone("ambientColor", [1, 1, 1]),
        alone("ambientIntensity", [0.2]),
        alone("shadowIntensity", [0]),
        alone("direction", [1, 0]),
      ],
    },
  ],
});

let lights: LightsView;
async function open(given: Given["answers"] = {}) {
  lights = { terrain: light(true), units: light(false) };
  desk = await openTerrain({
    answers: {
      "light.lights": () => answered(lights),
      "light.stock": () => answered([{ name: "Felwood", tileset: "C" }]),
      "light.addPoint": () => answered(1),
      ...given,
    },
  });
  showAreas(desk);
  desk.editor.use("light");
  await waitFor(() => expect(desk.editor.light.values).toHaveLength(6));
  flushSync();
  return desk.editor;
}
/** Has the core keep what it is sent of a point, as the real one does, and say so. */
const keeps: Given["answers"] = {
  "light.setPoint": ({ quality, point, hour, value }: SetLightPointArgs) => {
    const [lamp] = lights.terrain.lamps;
    const values = (lamp?.values ?? []).map((each) => {
      const before = each.points[point];
      if (each.quality !== quality || !before) return each;
      const now = { hour: hour ?? before.hour, value: value ?? before.value };
      return { ...each, points: each.points.with(point, now) };
    });
    lights = { ...lights, terrain: { ...lights.terrain, lamps: [{ name: "Sun", values }] } };
    desk.relit();
    return answered();
  },
};
/** The edits sent of the lights, by the name after the dot. */
const sent = () =>
  desk.core.asked
    .filter(({ command }) => command.startsWith("light."))
    .map(({ command, args }) => [command.slice(6), args])
    .filter(([name]) => name !== "lights" && name !== "stock");
const point = (name: string) => screen.getByRole<HTMLButtonElement>("button", { name });
const line = (name: string) => {
  const box = within(screen.getByRole("group", { name })).getByRole("presentation");
  return box as HTMLElement;
};
const run = (key: string) => {
  const command = commandsOf(desk.editor, desk.shell, desk.lists).find(
    ({ keys, ready }) => keys.includes(key) && (ready?.() ?? true),
  );
  command?.run();
  flushSync();
  return command?.id;
};
const color = { kind: "terrain", lamp: 0, quality: "color" };

describe("the Light tool", () => {
  it("shows the map's own light, and only shows the tileset's", async () => {
    await open();
    expect(point("Colour at 18:00").disabled).toBe(false);
    const own = areas.shelf().getByRole<HTMLInputElement>("checkbox");
    expect(own.checked).toBe(true);
    await fireEvent.click(areas.shelf().getByRole("radio", { name: "Units" }));
    expect([own.checked, point("Colour at 18:00").disabled]).toEqual([false, true]);
    await fireEvent.dblClick(line("Colour"), { clientX: 60 });
    expect(sent()).toEqual([]);
    await fireEvent.click(own);
    expect(sent()).toEqual([["turn", { kind: "units", on: true, mode: "de" }]]);
  });

  it("shows the map at the hour that a line is pressed at, with its light", async () => {
    const editor = await open();
    editor.layers = { ...editor.layers, lighting: false };
    await fireEvent.pointerDown(line("Strength"), { button: 0, clientX: 65 });
    expect([editor.sight.hour, editor.layers.lighting]).toEqual([6.5, true]);
    await fireEvent.pointerMove(line("Strength"), { clientX: 500 });
    expect(editor.sight.hour).toBe(24);
    await waitFor(() =>
      expect(desk.core.asked.at(-1)).toEqual({
        command: "terrain.lights",
        args: { mode: "de", hour: 24 },
      }),
    );
    await fireEvent.click(screen.getByRole("button", { name: "24:00" }));
    expect(editor.sight.hour).toBe(12);
  });

  it("makes a point where a line is double-clicked, and chooses it", async () => {
    const editor = await open();
    await fireEvent.dblClick(line("Colour"), { clientX: 181 });
    await waitFor(() => expect(editor.light.chosen?.mark).toEqual({ quality: "color", point: 1 }));
    expect(sent()).toEqual([["addPoint", { ...color, hour: 18 }]]);
    expect(editor.sight.hour).toBe(18);
  });

  it("takes the point chosen away with Delete, and lets go of it with Esc before the tool", async () => {
    const editor = await open();
    expect(run("Delete")).toBeUndefined();
    await fireEvent.click(point("Colour at 18:00"));
    expect(editor.sight.hour).toBe(18);
    expect(run("Delete")).toBe("deleteObject");
    await waitFor(() => expect(editor.light.chosen).toBeNull());
    expect(sent()).toEqual([["removePoint", { ...color, point: 1 }]]);
    await fireEvent.click(point("Colour at 18:00"));
    editor.letGo();
    expect([editor.light.chosen, editor.tools.group]).toEqual([null, "light"]);
    editor.letGo();
    expect(editor.tools.group).toBe("select");
  });
});

it("the hours, the points and the lights leave the keys of back and forward to the window", async () => {
  const editor = await open();
  const { hour } = editor.sight;
  const back = { key: "ArrowLeft", altKey: true };
  // True when nothing took the key.
  expect(await fireEvent.keyDown(screen.getByRole("slider", { name: "Hour" }), back)).toBe(true);
  expect(await fireEvent.keyDown(point("Colour at 18:00"), back)).toBe(true);
  const ofTerrain = areas.shelf().getByRole("radio", { checked: true });
  expect(await fireEvent.keyDown(ofTerrain, back)).toBe(true);
  expect(ofTerrain.ariaChecked).toBe("true");
  expect(editor.sight.hour).toBe(hour);
  expect(sent()).toEqual([]);
});

describe("a point dragged", () => {
  const hold = (name: string, at: { clientX: number; clientY: number }) =>
    fireEvent.pointerDown(point(name), { button: 0, pointerId: 1, ...at });

  it("follows the mouse in time by quarters, between those beside it, as one edit", async () => {
    const editor = await open();
    const held = point("Colour at 18:00");
    await hold("Colour at 18:00", { clientX: 180, clientY: 50 });
    // A click moves a bit too.
    await fireEvent.pointerMove(held, { clientX: 182, clientY: 50 });
    expect(sent()).toEqual([]);
    for (const clientX of [170, 171, 161]) {
      await fireEvent.pointerMove(held, { clientX, clientY: 90 });
    }
    expect([editor.light.chosen?.hour, editor.sight.hour]).toEqual([16, 16]);
    await fireEvent.pointerMove(held, { clientX: 900, clientY: 90 });
    expect(editor.light.chosen?.hour).toBeCloseTo(24 - 1 / 60);
    await fireEvent.pointerUp(held);
    await waitFor(() => expect(editor.light.isHeld).toBe(false));
    const steps = sent().map(([name, args]) => [name, args as Record<string, unknown>] as const);
    // What came while the first was under way went together.
    expect(steps.map(([name]) => name)).toEqual(["setPoint", "setPoint"]);
    expect(steps[0]?.[1]).toMatchObject({ ...color, point: 1, hour: 17 });
    expect(steps[0]?.[1].trail).toBe(steps[1]?.[1].trail);
    // The core's answer has the last word.
    expect(editor.light.chosen?.hour).toBe(18);
  });

  it("follows it up and down in strength, and the first of the day only so", async () => {
    const editor = await open();
    await hold("Strength at 00:00", { clientX: 0, clientY: 50 });
    // The row's top is a bit over its highest value.
    await fireEvent.pointerMove(point("Strength at 00:00"), { clientX: 90, clientY: 0 });
    expect(editor.light.chosen?.hour).toBe(0);
    expect(editor.light.chosen?.value[0]).toBeCloseTo(0.5 + 0.55);
    await fireEvent.pointerUp(point("Strength at 00:00"));
    await waitFor(() => expect(editor.light.isHeld).toBe(false));
    expect(sent()).toEqual([
      ["setPoint", expect.objectContaining({ quality: "intensity", point: 0, value: [1.05] })],
    ]);
    expect(sent()[0]?.[1]).not.toHaveProperty("hour");
  });

  it("is let go of when its row or its disc goes", async () => {
    const editor = await open();
    await hold("Colour at 18:00", { clientX: 180, clientY: 50 });
    await fireEvent.pointerMove(point("Colour at 18:00"), { clientX: 100, clientY: 50 });
    expect(editor.light.isHeld).toBe(true);
    editor.use("select");
    await waitFor(() => expect(editor.light.isHeld).toBe(false));

    editor.use("light");
    flushSync();
    await fireEvent.click(point("Height in the sky at 00:00"));
    const disc = areas.inspector().getByRole("img");
    await fireEvent.pointerDown(disc, { button: 0, clientX: 120, clientY: 0 });
    expect(editor.light.isHeld).toBe(true);
    editor.use("select");
    await waitFor(() => expect(editor.light.isHeld).toBe(false));
  });

  it("goes back when the core refuses", async () => {
    const editor = await open({ "light.setPoint": () => refused("off", "It is off.") });
    await hold("Colour at 18:00", { clientX: 180, clientY: 50 });
    await fireEvent.pointerMove(point("Colour at 18:00"), { clientX: 100, clientY: 50 });
    await fireEvent.pointerUp(point("Colour at 10:00"));
    await waitFor(() => expect(editor.light.isHeld).toBe(false));
    expect([editor.light.chosen?.hour, desk.said]).toEqual([18, ["It is off."]]);
  });
});

describe("the point chosen", () => {
  it("has its hour and value in the inspector", async () => {
    const editor = await open(keeps);
    await fireEvent.click(point("Strength at 12:00"));
    const hour = areas.inspector().getByRole<HTMLInputElement>("textbox", { name: "Hour" });
    expect(hour.value).toBe("12:00");
    await fireEvent.input(hour, { target: { value: "13:30" } });
    await fireEvent.blur(hour);
    const strength = areas.inspector().getByRole("textbox", { name: "Strength" });
    await fireEvent.input(strength, { target: { value: "20" } });
    await fireEvent.blur(strength);
    const place = { kind: "terrain", lamp: 0, quality: "intensity", point: 1 };
    await waitFor(() =>
      expect(sent()).toEqual([
        ["setPoint", { ...place, hour: 13.5 }],
        ["setPoint", { ...place, value: [9.999999] }],
      ]),
    );
    await fireEvent.click(areas.inspector().getByRole("button", { name: "Use all day" }));
    await waitFor(() =>
      expect(editor.light.chosen?.mark).toEqual({ quality: "intensity", point: 0 }),
    );
    expect(sent().at(-1)).toEqual([
      "holdValue",
      { kind: "terrain", lamp: 0, quality: "intensity", hour: 13.5 },
    ]);
  });

  it("goes on by each arrow key, however fast they come", async () => {
    const { light, sight } = await open(keeps);
    light.choose({ quality: "intensity", point: 1 });
    flushSync();
    const at = (name: string) => screen.findByRole("button", { name });
    const [key, other] = [{ key: "ArrowRight" }, { key: "ArrowDown" }];
    const noon = await at("Strength at 12:00");
    for (const each of [key, key, key, other, other]) void fireEvent.keyDown(noon, each);
    await waitFor(() => expect(light.values[1]?.points[1]?.hour).toBe(12.75));
    await waitFor(() => expect(sent()).toHaveLength(5));
    await waitFor(() => expect(sight.hour).toBe(12.75));
    const now = lights.terrain.lamps[0]?.values[1]?.points[1];
    expect(now).toEqual({ hour: 12.75, value: [expect.closeTo(0.9)] });
    expect(light.chosen).toMatchObject({ hour: 12.75, value: [expect.closeTo(0.9)] });
  });

  it("is where it was when the core refuses an arrow key", async () => {
    const { light } = await open({ "light.setPoint": () => refused("off", "It is off.") });
    light.choose({ quality: "intensity", point: 1 });
    const moved = light.set({ hour: 13 });
    expect(light.chosen?.hour).toBe(13);
    await moved;
    expect(light.chosen?.hour).toBe(12);
  });

  it("keeps its bearing in the sky while it stands straight up, where another can be typed", async () => {
    const { light } = await open(keeps);
    light.choose({ quality: "direction", point: 0 });
    flushSync();
    const box = (name: string) =>
      areas.inspector().getByRole<HTMLInputElement>("textbox", { name });
    const type = async (name: string, text: string) => {
      await fireEvent.input(box(name), { target: { value: text } });
      await fireEvent.blur(box(name));
      await waitFor(() => expect(box(name).value).toBe(text));
      // Until the core has it.
      await new Promise((resolve) => setTimeout(resolve, 20));
      flushSync();
      return [box("From °").value, box("Height °").value];
    };
    expect(await type("From °", "135")).toEqual(["135", "0"]);
    expect(await type("Height °", "90")).toEqual(["135", "90"]);
    expect(await type("Height °", "85")).toEqual(["135", "85"]);
    await type("Height °", "90");
    const before = sent().length;
    expect(await type("From °", "200")).toEqual(["200", "90"]);
    // That is the same place in the sky.
    expect(sent()).toHaveLength(before);
    expect(await type("Height °", "85")).toEqual(["200", "85"]);
  });

  it("shows each colour on the map while one is picked, as one edit", async () => {
    await open();
    await fireEvent.click(point("Colour at 18:00"));
    await fireEvent.click(areas.inspector().getByRole("button", { name: "Colour" }));
    const code = await screen.findByRole("textbox", { name: "Colour code" });
    await fireEvent.input(code, { target: { value: "#00ff00" } });
    await waitFor(() => expect(sent()).toHaveLength(1));
    await fireEvent.input(code, { target: { value: "#0000ff" } });
    await fireEvent.click(screen.getByRole("button", { name: "Set" }));
    await waitFor(() => expect(sent()).toHaveLength(2));
    const [first, second] = sent().map(([, args]) => args as { value: number[]; trail: number });
    expect([first?.value, second?.value]).toEqual([
      [0, 1, 0],
      [0, 0, 1],
    ]);
    expect(first?.trail).toBe(second?.trail);
  });

  it("is no longer held when it goes while a colour is picked for it", async () => {
    const editor = await open();
    for (const leave of [() => editor.light.remove(), () => editor.use("select")]) {
      editor.use("light");
      flushSync();
      await fireEvent.click(point("Colour at 18:00"));
      await fireEvent.click(areas.inspector().getByRole("button", { name: "Colour" }));
      const code = await screen.findByRole("textbox", { name: "Colour code" });
      await fireEvent.input(code, { target: { value: "#00ff00" } });
      expect(editor.light.isHeld).toBe(true);
      // The other light has no such point.
      editor.light.kind = "units";
      expect(editor.light.values[0]?.points[1]?.value).toEqual([1, 0, 0]);
      editor.light.kind = "terrain";
      editor.light.choose({ quality: "color", point: 1 });
      await leave();
      await waitFor(() => expect(editor.light.isHeld).toBe(false));
      expect(screen.queryByRole("textbox", { name: "Colour code" })).toBeNull();
    }
  });

  it("stands in the sky where its disc is pressed, no lower than the horizon", async () => {
    await open();
    await fireEvent.pointerDown(point("Height in the sky at 00:00"), { button: 0 });
    await fireEvent.pointerUp(point("Height in the sky at 00:00"));
    const disc = areas.inspector().getByRole("img");
    // 240 by 100 pixels: the middle of the top is north, straight on the horizon.
    await fireEvent.pointerDown(disc, { button: 0, clientX: 120, clientY: 0 });
    await fireEvent.pointerMove(disc, { clientX: 120, clientY: -80 });
    await fireEvent.pointerUp(disc);
    await waitFor(() => expect(desk.editor.light.isHeld).toBe(false));
    const values = sent().map(([, args]) => (args as { value: number[] }).value);
    expect(values.at(-1)?.map((part) => Math.round(part * 1e6) / 1e6)).toEqual([0, 1]);
  });

  it("is let go of when the light or the map is another", async () => {
    const editor = await open();
    await fireEvent.click(point("Colour at 18:00"));
    await fireEvent.click(areas.shelf().getByRole("radio", { name: "Units" }));
    expect(editor.light.chosen).toBeNull();
    editor.light.kind = "terrain";
    editor.light.choose({ quality: "color", point: 1 });
    // An undo can take it away.
    lights = { terrain: light(false), units: light(false) };
    desk.relit();
    await waitFor(() => expect(editor.light.chosen).toBeNull());
  });
});

describe("what else happens to the light", () => {
  /** The core tells of an undo, and the page has the light as it is then. */
  const undone = async () => {
    desk.relit();
    await desk.editor.drawn.caughtUp();
    await new Promise((resolve) => setTimeout(resolve, 50));
    flushSync();
  };
  it("keeps the point chosen when an undo brings back one before it", async () => {
    const editor = await open();
    await fireEvent.click(point("Colour at 18:00"));
    lights.terrain.lamps[0]?.values[0]?.points.splice(1, 0, { hour: 6, value: [0, 1, 0] });
    await undone();
    expect(editor.light.chosen?.hour).toBe(18);
  });
  it("has no point chosen once an undo takes it away", async () => {
    const editor = await open();
    await fireEvent.click(point("Colour at 18:00"));
    lights.terrain.lamps[0]?.values[0]?.points.splice(1, 1);
    await undone();
    expect(editor.light.chosen).toBeNull();
  });
  it("follows a point that an undo moves back, with the map at its hour", async () => {
    const editor = await open();
    await fireEvent.click(point("Colour at 18:00"));
    lights.terrain.lamps[0]?.values[0]?.points.splice(1, 1, { hour: 16, value: [1, 0, 0] });
    await undone();
    expect([editor.light.chosen?.hour, editor.sight.hour]).toEqual([16, 16]);
  });
  it("leaves the hour that a line is pressed at, when a value was typed before", async () => {
    const editor = await open();
    await fireEvent.click(point("Strength at 12:00"));
    const strength = areas.inspector().getByRole("textbox", { name: "Strength" });
    await fireEvent.input(strength, { target: { value: "0.7" } });
    // The press takes the focus from the box, which sends what is typed.
    await fireEvent.pointerDown(line("Colour"), { button: 0, clientX: 60 });
    await fireEvent.blur(strength);
    expect([editor.sight.hour, sent().length]).toEqual([6, 1]);
    await editor.drawn.caughtUp();
    await new Promise((resolve) => setTimeout(resolve, 50));
    expect(editor.sight.hour).toBe(6);
  });
  it("does not choose a new point once another tool is in hand", async () => {
    const editor = await open();
    await fireEvent.dblClick(line("Colour"), { clientX: 60 });
    editor.use("select");
    await editor.drawn.caughtUp();
    await new Promise((resolve) => setTimeout(resolve, 50));
    expect(editor.light.chosen).toBeNull();
  });
  it("takes one point away when Delete comes twice", async () => {
    const editor = await open();
    await fireEvent.click(point("Colour at 18:00"));
    run("Delete");
    run("Delete");
    await waitFor(() => expect(editor.light.chosen).toBeNull());
    expect(sent()).toHaveLength(1);
  });
  it("has the point chosen again when it cannot be taken away", async () => {
    const editor = await open({ "light.removePoint": () => refused("firstPoint", "It stays.") });
    await fireEvent.click(point("Colour at 00:00"));
    run("Delete");
    await waitFor(() => expect(desk.said).toEqual(["It stays."]));
    await waitFor(() => expect(editor.light.chosen?.mark).toEqual({ quality: "color", point: 0 }));
  });
  it("lets go of a point that is taken away while it is dragged", async () => {
    await open();
    const held = point("Colour at 18:00");
    await fireEvent.pointerDown(held, { button: 0, pointerId: 1, clientX: 180, clientY: 50 });
    await fireEvent.pointerMove(held, { clientX: 170, clientY: 50 });
    run("Delete");
    await waitFor(() => expect(desk.editor.light.chosen).toBeNull());
    await fireEvent.pointerMove(held, { clientX: 160, clientY: 50 });
    // The point goes once what was dragged is there: the next test's core would have it, were it not waited for.
    await waitFor(() => expect(sent().map(([name]) => name)).toEqual(["setPoint", "removePoint"]));
  });
  it("lets go of a point that an undo moves while it is dragged", async () => {
    const editor = await open();
    const held = point("Colour at 18:00");
    await fireEvent.pointerDown(held, { button: 0, pointerId: 1, clientX: 180, clientY: 50 });
    await fireEvent.pointerMove(held, { clientX: 170, clientY: 50 });
    await undone();
    lights.terrain.lamps[0]?.values[0]?.points.splice(1, 1);
    await undone();
    const before = sent().length;
    await fireEvent.pointerMove(held, { clientX: 160, clientY: 50 });
    expect([sent().slice(before), editor.light.isHeld]).toEqual([[], false]);
  });
  it("shows the colour that an undo gives back while one is picked", async () => {
    const editor = await open();
    const points = lights.terrain.lamps[0]?.values[0]?.points ?? [];
    const relit = async () => {
      desk.relit();
      await editor.drawn.caughtUp();
      await new Promise((resolve) => setTimeout(resolve, 50));
    };
    await fireEvent.click(point("Colour at 18:00"));
    await fireEvent.click(areas.inspector().getByRole("button", { name: "Colour" }));
    const code = await screen.findByRole("textbox", { name: "Colour code" });
    await fireEvent.input(code, { target: { value: "#00ff00" } });
    await waitFor(() => expect(sent()).toHaveLength(1));
    points[1] = { hour: 18, value: [0, 1, 0] };
    await relit();
    points[1] = { hour: 18, value: [1, 0, 0] };
    await relit();
    expect(editor.light.chosen?.value).toEqual([1, 0, 0]);
  });
  it("ends the picking of a colour when its point is dragged", async () => {
    await open();
    await fireEvent.click(point("Colour at 18:00"));
    await fireEvent.click(areas.inspector().getByRole("button", { name: "Colour" }));
    const code = await screen.findByRole("textbox", { name: "Colour code" });
    await fireEvent.input(code, { target: { value: "#00ff00" } });
    const held = point("Colour at 18:00");
    await fireEvent.pointerDown(held, { button: 0, pointerId: 1, clientX: 180, clientY: 50 });
    await fireEvent.pointerMove(held, { clientX: 170, clientY: 50 });
    await waitFor(() => expect(screen.queryByRole("textbox", { name: "Colour code" })).toBeNull());
    expect(desk.editor.light.chosen?.hour).toBe(17);
  });
  it("gives the focus to the colour's picker, and back to its button after", async () => {
    await open();
    await fireEvent.click(point("Colour at 18:00"));
    const button = areas.inspector().getByRole("button", { name: "Colour" });
    button.focus();
    await fireEvent.click(button);
    const code = await screen.findByRole("textbox", { name: "Colour code" });
    const panel = screen.getByRole("dialog", { name: "Colour" });
    await waitFor(() => expect(panel.contains(document.activeElement)).toBe(true));
    await fireEvent.keyDown(code, { key: "Escape" });
    await waitFor(() => expect(document.activeElement).toBe(button));
    expect(screen.queryByRole("dialog", { name: "Colour" })).toBeNull();
  });
  it("shows the hour of a point of the tileset's light that is pressed", async () => {
    const editor = await open();
    await fireEvent.click(areas.shelf().getByRole("radio", { name: "Units" }));
    await fireEvent.pointerDown(point("Colour at 18:00"), { button: 0, clientX: 180 });
    expect(editor.sight.hour).toBe(18);
  });
  it("gives its drags numbers that no page before had, as strokes and placed things have", async () => {
    const { light } = await open();
    light.choose({ quality: "intensity", point: 0 });
    const drag = light.drag();
    drag?.move({ value: [0.9] });
    await drag?.end();
    const [, args] = sent().find(([name]) => name === "setPoint") as [string, { trail: number }];
    expect(args.trail).toBeGreaterThan(Date.now() - 60_000);
  });
  it("lets a first point that is later than midnight be moved and taken away", async () => {
    await open();
    lights.terrain.lamps[0]?.values[0]?.points.splice(0, 1);
    await undone();
    await fireEvent.click(point("Colour at 18:00"));
    const inspector = areas.inspector();
    expect(inspector.getByRole("textbox", { name: "Hour" })).toBeTruthy();
    expect(inspector.getByRole<HTMLButtonElement>("button", { name: "Delete" }).disabled).toBe(
      false,
    );
  });
  it("has room for its hours in a small window", async () => {
    await open();
    const hours = areas.shelf().getByRole("slider", { name: "Hour" });
    // The shelf scrolls when it is narrower. The names beside the hours have 148 pixels of it.
    expect(hours.closest(".min-w-\\[400px\\]")).not.toBeNull();
  });
});

describe("a light from elsewhere", () => {
  it("is one of the game's, the other one's, or a file's", async () => {
    await open({ "light.export": () => answered("C:\\Lights\\Red.mdl") });
    const shelf = areas.shelf();
    await fireEvent.click(shelf.getByRole("button", { name: "Copy to units" }));
    await fireEvent.click(shelf.getByRole("button", { name: "Import…" }));
    await waitFor(() => expect(systemDialogOpen()).toBe(false));
    await fireEvent.click(shelf.getByRole("button", { name: "Export…" }));
    await waitFor(() => expect(desk.said).toEqual(["The light is in C:\\Lights\\Red.mdl."]));
    void desk.editor.light.start("C");
    expect(sent()).toEqual([
      ["copy", { from: "terrain" }],
      ["import", { kind: "terrain", path: null }],
      ["export", { kind: "terrain", mode: "de", path: null }],
      ["start", { kind: "terrain", tileset: "C", mode: "de" }],
    ]);
  });

  it("is asked for by its path where the core has no window", async () => {
    await open({
      "light.import": ({ path }: { path: string | null }) => {
        if (path === null) return refused("noDialogs");
        return path === "good.mdl" ? answered() : refused("notALight", "No light.");
      },
    });
    await fireEvent.click(areas.shelf().getByRole("button", { name: "Import…" }));
    const dialog = await screen.findByRole("dialog", { name: "Import light" });
    const box = within(dialog).getByRole("textbox");
    const go = async (path: string) => {
      await fireEvent.input(box, { target: { value: path } });
      await fireEvent.click(within(dialog).getByRole("button", { name: "Import" }));
    };
    await go("bad.mdl");
    // It stays, for another path.
    await waitFor(() => expect(desk.said).toEqual(["No light."]));
    expect(desk.editor.light.asks).toBe("import");
    await go("good.mdl");
    await waitFor(() => expect(desk.editor.light.asks).toBeNull());
  });
});
