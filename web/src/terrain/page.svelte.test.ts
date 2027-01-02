// @vitest-environment jsdom
import { cleanup, fireEvent, screen, waitFor } from "@testing-library/svelte";
import { flushSync } from "svelte";
import { afterEach, describe, expect, it, vi } from "vitest";
import type { Palette } from "../bridge/index.ts";
import { answered, refused } from "../bridge/testing.ts";
import { entryOf } from "../lists/testing.ts";
import { cameraMark, fakeScreen, footman, regionMark } from "../mapView/testing.ts";
import { remembered } from "../settings/index.ts";
import { useFolder } from "../settings/testing.ts";
import { commandsOf } from "./commands.ts";
import { areas, type Desk, type Given, openTerrain, showAreas } from "./desk.svelte.testing.ts";
import { terrain } from "./index.ts";

let desk: Desk;
afterEach(() => {
  cleanup();
  desk.stop();
  vi.unstubAllGlobals();
});

async function open(given: Given = {}) {
  desk = await openTerrain(given);
  showAreas(desk);
  return desk.editor;
}
/** The command of the page that has a key. */
const commandWith = (key: string) =>
  commandsOf(desk.editor, desk.shell, desk.lists).find(({ keys }) => keys.includes(key));
const withId = (id: string) =>
  commandsOf(desk.editor, desk.shell, desk.lists).find((command) => command.id === id);
const map = () => screen.getByRole("application", { name: "Map" });
const button = (name: string) => screen.getByRole("button", { name });
const { contents, inspector, shelf } = areas;

describe("the toolbar's tools", () => {
  it("are put in the user's hand, and Select when they are put away", async () => {
    const editor = await open();
    expect([editor.tools.group, button("Select").ariaPressed]).toEqual(["select", "true"]);
    await fireEvent.click(button("Cliffs"));
    expect([editor.tools.group, button("Cliffs").ariaPressed]).toEqual(["cliffs", "true"]);
    shelf().getByRole("radio", { name: "Ramp" });
    await fireEvent.click(button("Cliffs"));
    expect([editor.tools.group, button("Select").ariaPressed]).toEqual(["select", "true"]);
    await fireEvent.click(button("Select Area"));
    expect([editor.tools.group, button("Select").ariaPressed]).toEqual(["selectArea", "false"]);
    shelf().getByRole("button", { name: "Paste" });
  });

  it("have a button each for Select and Move, which name the key that they share", async () => {
    desk = await openTerrain();
    vi.spyOn(desk.shell, "keyOf").mockImplementation((id) => (id === "selectThings" ? "Q" : ""));
    showAreas(desk);
    const { editor } = desk;
    const pressed = () => [button("Select").ariaPressed, button("Move").ariaPressed];
    expect([button("Select").title, button("Move").title]).toEqual(["Select (Q)", "Move (Q)"]);
    await fireEvent.click(button("Select"));
    expect([editor.tools.group, ...pressed()]).toEqual(["select", "true", "false"]);
    await fireEvent.click(button("Move"));
    expect([editor.tools.group, ...pressed()]).toEqual(["move", "false", "true"]);
    await fireEvent.click(button("Move"));
    expect([editor.tools.group, ...pressed()]).toEqual(["select", "true", "false"]);
  });
});

it("the shelf's choices leave the keys of back and forward to the window", async () => {
  await open();
  await fireEvent.click(button("Cliffs"));
  const picked = () =>
    shelf()
      .getAllByRole("radio")
      .filter((each) => each.ariaChecked === "true");
  const before = picked();
  expect(before).not.toHaveLength(0);
  for (const radio of before) {
    radio.focus();
    // True when nothing took the key.
    expect(await fireEvent.keyDown(radio, { key: "ArrowRight", altKey: true })).toBe(true);
  }
  expect(picked()).toEqual(before);
});

describe("the Tools menu", () => {
  it("shows the map first, whatever page asks for one of its dialogs", async () => {
    desk = await openTerrain();
    const show = vi.fn();
    const { everywhere = [], page } = terrain(
      { ...desk.shell, map: desk.shell.map, show },
      desk.lists,
    );
    const { editor } = page.stage.props as { editor: typeof desk.editor };
    const inMenu = everywhere.filter(({ menu }) => menu !== undefined);
    expect(inMenu.map(({ id, menu }) => [id, menu])).toEqual([
      ["findReplace", "tools.1"],
      ["mapHeights", "tools.1"],
      ["makeMinimap", "tools.2"],
    ]);
    await everywhere.find(({ id }) => id === "findReplace")?.run();
    expect([show.mock.calls, editor.dialog]).toEqual([[["showTerrain"]], "findReplace"]);
  });
});

it("joins maps to this one where they were laid, shows it, and says what was left out", async () => {
  const notes = ["12 things had no room."];
  desk = await openTerrain({ answers: { "terrain.composite": () => answered(notes) } });
  const show = vi.fn();
  const { compositeMaker } = terrain({ ...desk.shell, map: desk.shell.map, show }, desk.lists);
  const laid = { pieces: [], left: -32, bottom: 64, doodads: true, blend: 2 };
  expect(await compositeMaker?.make(laid)).toEqual(notes);
  expect([desk.sent, show.mock.calls]).toEqual([[["composite", laid]], [["showTerrain"]]]);
});

describe("the minimap", () => {
  it("is as sharp as the screen, also once the window is on one of another scale", async () => {
    const moveTo = fakeScreen();
    await open();
    const minimap = screen.getByLabelText<HTMLCanvasElement>("Minimap");
    expect([minimap.width, minimap.height]).toEqual([168, 168]);
    moveTo(1.5);
    flushSync();
    expect([minimap.width, minimap.height]).toEqual([252, 252]);
  });

  it("has nothing of the map before on it when another one has nothing to draw", async () => {
    const editor = await open();
    const minimap = screen.getByLabelText<HTMLCanvasElement>("Minimap");
    const drawn: string[] = [];
    vi.spyOn(minimap, "getContext").mockReturnValue({
      putImageData: () => drawn.push("the map"),
      clearRect: () => drawn.push("nothing"),
    } as never);
    const picture = vi.spyOn(editor.view, "picture").mockResolvedValue({ width: 168 } as ImageData);
    editor.pictures++;
    await vi.waitFor(() => expect(drawn).toEqual(["the map"]));
    // A map whose ground cannot be read has nothing to draw.
    picture.mockResolvedValue(null);
    desk.openAnother();
    await new Promise((done) => setTimeout(done, 800));
    expect(drawn.at(-1)).toBe("nothing");
  });

  it("moves the view by a drag that began on it, not by one that comes over it", async () => {
    const { view } = await open();
    const minimap = screen.getByLabelText("Minimap");
    // jsdom has neither of the two.
    let caught = false;
    Object.assign(minimap, {
      setPointerCapture: () => (caught = true),
      hasPointerCapture: () => caught,
    });
    const move = vi.spyOn(view, "moveOver");
    // The text of a number is being selected in the inspector, and the mouse goes on over the minimap.
    await fireEvent.pointerMove(minimap, { buttons: 1, clientX: 40, clientY: 40 });
    expect(move).not.toHaveBeenCalled();
    await fireEvent.pointerDown(minimap, { buttons: 1, clientX: 40, clientY: 40 });
    await fireEvent.pointerMove(minimap, { buttons: 1, clientX: 50, clientY: 40 });
    expect(move).toHaveBeenCalledTimes(2);
  });
});

describe("the gizmo", () => {
  it("lies over the map with a part that says what the mouse would do, or does", async () => {
    const editor = await open();
    const { canvas } = editor.view;
    Object.assign(canvas, { width: 600, height: 600 });
    Object.defineProperties(canvas, {
      clientWidth: { value: 600 },
      clientHeight: { value: 600 },
      getBoundingClientRect: { value: () => new DOMRect(0, 0, 600, 600) },
    });
    editor.view.move({ x: 0, y: 0, z: 0, distance: 1000, yaw: 0, pitch: Math.PI / 2 });
    editor.use("move");
    flushSync();
    const parts = () => [...document.querySelectorAll("[data-part]")];
    const cursor = () => map().style.cursor;
    expect(parts()).toEqual([]);
    editor.chosen.choose([1]);
    flushSync();
    expect(parts()).toHaveLength(3);
    desk.move(200, 100);
    expect(cursor()).toBe("");
    desk.move(360, 300);
    expect(cursor()).toBe("move");
    editor.use("rotate");
    flushSync();
    expect(parts()).toHaveLength(1);
    desk.move(216, 300);
    expect(cursor()).toBe("grab");
    desk.press(216, 300);
    flushSync();
    expect(cursor()).toBe("grabbing");
    desk.release(216, 300);
  });
});

describe("how the user looks at the map", () => {
  const run = (key: string) => {
    void commandWith(key)?.run();
    flushSync();
  };
  const chosenThings = () => [1, 2, 3].map((number) => footman({ number, x: number * 100 }));

  it("has circles around what is chosen, faint ones under a gizmo", async () => {
    const editor = await open({ things: chosenThings() });
    const circles = vi.spyOn(editor.view, "choose");
    editor.chosen.choose([1, 2]);
    flushSync();
    expect([editor.gizmo.isThere, circles.mock.lastCall]).toEqual([false, [[1, 2], false]]);
    run("Q");
    expect([editor.gizmo.isThere, circles.mock.lastCall]).toEqual([true, [[1, 2], true]]);
    run("Q");
    expect([editor.gizmo.isThere, circles.mock.lastCall]).toEqual([false, [[1, 2], false]]);
    expect(document.querySelector("[data-part]")).toBeNull();
  });

  it("has how many frames a second are drawn over the map, only while that is switched on", async () => {
    const { view } = await open();
    const heard = vi.spyOn(view, "heard", "set");
    void withId("fpsCounter")?.run();
    flushSync();
    heard.mock.lastCall?.[0]?.(58);
    flushSync();
    screen.getByText("58 FPS");
    void withId("fpsCounter")?.run();
    flushSync();
    expect([heard.mock.lastCall, screen.queryByText("58 FPS")]).toEqual([[null], null]);
  });

  it("switches the camera's bounds", async () => {
    const { sight } = await open();
    expect(sight.limited).toBe(true);
    void withId("limitCamera")?.run();
    expect(sight.limited).toBe(false);
  });

  it("has the bars over every view, and stays at the game camera's angles but for a look through a camera", async () => {
    const cameras = [cameraMark({ distance: 1200, rotation: 0 })];
    const { chosen, view } = await open({ cameras });
    const looks = () => {
      flushSync();
      const bars = document.querySelectorAll(".bg-black.inset-x-0").length;
      return [view.camera.distance, view.camera.yaw, bars];
    };
    view.move({ ...view.camera, distance: 900, yaw: 1 });
    void withId("letterbox")?.run();
    expect(looks()).toEqual([900, 1, 2]);
    void withId("letterbox")?.run();
    void withId("lockCamera")?.run();
    expect(looks()).toEqual([1650, 0, 0]);
    chosen.mark = { kind: "camera", number: 1 };
    run("0");
    expect(looks()).toEqual([1200, expect.closeTo(Math.PI / 2), 2]);
    view.move({ ...view.camera, x: 700 });
    expect(looks()).toEqual([1650, 0, 0]);
    void withId("lockCamera")?.run();
    expect(looks()).toEqual([1650, 0, 0]);
    view.move({ ...view.camera, distance: 900, yaw: 1 });
    expect(looks()).toEqual([900, 1, 0]);
  });

  it("looks as the game's camera, or through the one chosen between bars, until it moves on", async () => {
    const { chosen, view } = await open();
    const bars = () => {
      flushSync();
      return document.querySelectorAll(".bg-black.inset-x-0").length;
    };
    view.move({ ...view.camera, distance: 900, yaw: 1 });
    run("0");
    expect([view.camera.distance, view.camera.yaw, bars()]).toEqual([1650, 0, 0]);
    chosen.mark = { kind: "camera", number: 1 };
    view.move({ ...view.camera, x: 700 });
    run("Numpad0");
    expect([view.camera.x, bars()]).toEqual([cameraMark().x, 2]);
    view.move({ ...view.camera, x: 700 });
    expect(bars()).toBe(0);
    run("0");
    expect(bars()).toBe(2);
  });
});

describe("the keys on the map", () => {
  it("move what is chosen with the arrows, and the view when nothing is", async () => {
    const editor = await open();
    editor.use("select");
    const press = (key: string) => fireEvent.keyDown(map().firstElementChild ?? map(), { key });
    await press("ArrowRight");
    expect(desk.sent).toEqual([]);
    editor.chosen.choose([1]);
    await press("ArrowRight");
    await waitFor(() => expect(desk.sent).toHaveLength(1));
    expect(desk.sent[0]?.[0]).toBe("move");
  });

  it("let go of what is chosen with Esc, unless a dialog has it", async () => {
    const editor = await open();
    editor.use("select");
    editor.chosen.choose([1]);
    editor.dialog = "heights";
    await screen.findByRole("dialog");
    await fireEvent.keyDown(screen.getByRole("dialog"), { key: "Escape" });
    await waitFor(() => expect(editor.dialog).toBeNull());
    expect(editor.chosen.numbers).toEqual([1]);
    flushSync();
    await fireEvent.keyDown(document.body, { key: "Escape" });
    expect(editor.chosen.numbers).toEqual([]);
  });

  it("are the commands' only when there is something for them to do", async () => {
    await open();
    const { commands } = terrain(desk.shell, desk.lists);
    const ready = commands.filter(({ ready }) => ready?.() ?? true).map(({ id }) => id);
    expect(ready).toEqual([
      ...[
        "paste",
        "selectAll",
        "overlap",
        "selectThings",
        "moveThings",
        "rotateThings",
        "scaleThings",
        "selectArea",
      ],
      ...["terrainTools", "groundTools", "cliffTools", "waterTools", "placeThings"],
      ...["regionTools", "cameraTools", "lightTools"],
      ...["nextGrid", "nextPathing", "doodadLayer", "unitLayer"],
      ...["regionLayer", "cameraLayer", "waterLayer", "shadowLayer", "lightLayer", "fogLayer"],
      ...["boundsLayer", "filterContents", "frameChosen", "frameMap", "snapCamera", "limitCamera"],
      ...["lockCamera", "letterbox", "fpsCounter"],
    ]);
  });

  it("turn and mirror what is chosen, place more of it, and go to its object", async () => {
    const { chosen, tools, use } = await open();
    use("select");
    chosen.choose([1]);
    void commandWith("F12")?.run();
    expect(desk.shown).toEqual([["unit", "hfoo"]]);
    for (const id of ["quarterLeft", "quarterRight", "mirrorLeftRight", "mirrorUpDown"])
      void withId(id)?.run();
    await waitFor(() =>
      expect(desk.sent).toEqual([
        ["arrange", { numbers: [1], how: "left" }],
        ["arrange", { numbers: [1], how: "right" }],
        ["arrange", { numbers: [1], how: "mirrorX" }],
        ["arrange", { numbers: [1], how: "mirrorY" }],
      ]),
    );
    void withId("placeMore")?.run();
    expect([tools.group, tools.placing.typeId]).toEqual(["place", "hfoo"]);
  });

  it("show and hide the parts of the map", async () => {
    const editor = await open();
    const layersWith = (id: string) => {
      void withId(id)?.run();
      return editor.layers;
    };
    expect(layersWith("waterLayer").water).toBe(false);
    expect(layersWith("waterLayer").water).toBe(true);
    expect(layersWith("boundsLayer").bounds).toBe(true);
    expect([...layersWith("doodadLayer").kinds]).toEqual(["unit", "item", "startLocation"]);
    expect(layersWith("unitLayer").kinds.size).toBe(0);
  });

  it("show the grid and the pathing as they showed last, and hide them", async () => {
    const editor = await open();
    const run = (key: string) => {
      void commandWith(key)?.run();
      return [editor.layers.grid, editor.layers.pathing];
    };
    expect([run("G"), run("P"), run("G"), run("P")]).toEqual([
      ["large", "none"],
      ["large", "ground"],
      ["none", "ground"],
      ["none", "none"],
    ]);
    editor.layers = { ...editor.layers, grid: "small", pathing: "naval" };
    expect([run("G"), run("P"), run("G"), run("P")].at(-1)).toEqual(["small", "naval"]);
  });

  it("size the brush in hand, and nothing when there is none", async () => {
    const editor = await open();
    const { tools } = editor;
    const ready = () => commandWith("[")?.ready?.();
    const run = (key: string) => commandWith(key)?.run();
    editor.use("place");
    expect(ready()).toBe(false);
    editor.use("ground");
    expect(ready()).toBe(true);
    tools.size = 7;
    for (const key of ["]", "]", "["]) run(key);
    editor.use("place");
    tools.placeKind("doodad");
    expect(ready()).toBe(true);
    for (const key of ["[", "]"]) run(key);
    expect([tools.size, tools.spread]).toEqual([7, { size: 2, shape: "circle" }]);
  });

  it("take the tools, and place what was chosen last of the same kind", async () => {
    const editor = await open();
    const { tools } = editor;
    const taken = (key: string) => {
      void commandWith(key)?.run();
      return tools.group;
    };
    expect([..."ERTQQQ1234567"].map(taken)).toEqual([
      ...["rotate", "scale", "selectArea", "select", "move", "select"],
      ...["ground", "cliffs", "water", "place", "regions", "cameras", "light"],
    ]);
    // The camera flies with it, so no tool is on it.
    expect(commandWith("W")).toBeUndefined();
    // The brush that was in hand last.
    expect(taken("B")).toBe("water");
    editor.use("place");
    tools.placeType("hfoo");
    editor.use("cameras");
    void commandWith("4")?.run();
    expect([tools.group, tools.placing.typeId]).toEqual(["place", "hfoo"]);
    editor.use("place");
    tools.placeKind("doodad");
    expect(tools.placing).toMatchObject({ kind: "doodad", typeId: "" });
  });
});

describe("the right button", () => {
  const press = async (ctrlKey: boolean) => {
    const at = { button: 2, clientX: 0, clientY: 0 };
    const canvas = map().firstElementChild as Element;
    await fireEvent(canvas, new MouseEvent("pointerdown", { bubbles: true, ctrlKey, ...at }));
    await fireEvent(canvas, new MouseEvent("pointerup", { bubbles: true, ...at }));
    await fireEvent.contextMenu(canvas, at);
    return screen.queryByRole("menu") !== null;
  };

  it("opens the menu with Ctrl only, also when that is let go first", async () => {
    const editor = await open();
    editor.use("select");
    expect(await press(false)).toBe(false);
    expect(await press(true)).toBe(true);
    await fireEvent.keyDown(screen.getByRole("menu"), { key: "Escape" });
    await waitFor(() => expect(screen.queryByRole("menu")).toBeNull());
    expect(await press(false)).toBe(false);
    // The keyboard's key for a menu.
    await fireEvent.contextMenu(map().firstElementChild as Element, { button: 0 });
    expect(screen.queryByRole("menu")).not.toBeNull();
  });

  it("sets how fast the camera flies with the wheel, which is remembered", async () => {
    useFolder({});
    const editor = await open();
    const canvas = map().firstElementChild as HTMLElement;
    const at = { button: 2, buttons: 2, bubbles: true };
    await fireEvent(canvas, new MouseEvent("pointerdown", at));
    await fireEvent.wheel(canvas, { deltaY: -100 });
    await fireEvent(canvas, new MouseEvent("pointerup", at));
    expect([editor.sight.flySpeed, remembered("flySpeed")]).toEqual([2400, 2400]);
    expect(desk.said).toEqual(["The camera flies at 120%"]);
  });
});

describe("a double click", () => {
  it("goes to the values of the thing chosen", async () => {
    const editor = await open();
    editor.use("select");
    await desk.hover(1);
    desk.press(0, 0);
    desk.release(0, 0);
    await fireEvent.dblClick(map());
    await waitFor(() =>
      expect(document.activeElement).toBe(inspector().getByRole("combobox", { name: "Player" })),
    );
  });
});

describe("the shelf", () => {
  const tile = (id: string, name: string, inMap: boolean) => ({
    id,
    name,
    texture: "",
    inMap,
    buildable: true,
    modes: [],
  });

  it("has the map's tiles to paint with, and the others of its tileset", async () => {
    const palette: Palette = {
      tiles: [tile("Ldrt", "Dirt", true), tile("Lgrs", "Grass", false)],
      cliffs: [],
    };
    const editor = await open({ answers: { "terrain.palette": () => answered(palette) } });
    editor.use("ground");
    await waitFor(() => shelf().getByRole("button", { name: "Dirt", pressed: true }));
    shelf().getByText("1 of 64");
    await fireEvent.click(shelf().getByRole("button", { name: "Grass" }));
    expect(editor.tools.tile).toBe("Lgrs");
  });

  it("says why the core could not say what there is", async () => {
    const editor = await open({
      answers: { "terrain.palette": () => refused("failed", "Broken.") },
    });
    editor.use("ground");
    await waitFor(() => expect(shelf().getByRole("alert").textContent).toBe("Broken."));
  });

  it("has the types to place, those picked by chance too, of one kind at a time", async () => {
    const objects = {
      unit: [entryOf("hkni", "Knight"), entryOf("hfoo", "Footman")],
      doodad: [entryOf("LOtr", "Rock")],
    };
    const editor = await open({ objects });
    editor.use("place");
    const types = () =>
      shelf()
        .getAllByRole("option")
        .map((option) => option.ariaLabel);
    await waitFor(() => expect(types()).toHaveLength(4));
    expect(types()).toEqual(["Footman", "Knight", "Random Building", "Random Unit"]);
    await fireEvent.input(shelf().getByRole("textbox", { name: "Name or id…" }), {
      target: { value: "kni" },
    });
    await fireEvent.click(shelf().getByRole("option", { name: /Knight/ }));
    expect(editor.tools.placing).toEqual({ kind: "unit", typeId: "hkni", owner: 0 });
    await fireEvent.click(shelf().getByRole("radio", { name: "Doodads" }));
    await waitFor(() => expect(types()).toEqual(["Rock"]));
    expect(editor.tools.placing.typeId).toBe("");
  });

  it("lets go with Esc of what a click places, also of a start location, before the Select tool comes", async () => {
    const editor = await open({ objects: { unit: [entryOf("hfoo", "Footman")] } });
    const esc = async () => {
      await fireEvent.keyDown(document.body, { key: "Escape" });
      flushSync();
      return [editor.tools.group, editor.tools.placing.typeId];
    };
    const starts = () => shelf().getByRole("radio", { name: "Start locations" });
    editor.use("place");
    await fireEvent.click(await shelf().findByRole("option", { name: /Footman/ }));
    expect(await esc()).toEqual(["place", ""]);
    expect(shelf().queryByRole("option", { selected: true })).toBeNull();
    await fireEvent.click(starts());
    expect(starts().ariaChecked).toBe("true");
    expect(await esc()).toEqual(["place", ""]);
    // It is there to click again.
    expect(starts().ariaChecked).toBe("false");
    await fireEvent.click(starts());
    expect(editor.tools.placing.typeId).toBe("sloc");
    await esc();
    expect(await esc()).toEqual(["select", ""]);
  });
});

describe("the inspector", () => {
  it("has the map itself while nothing is chosen", async () => {
    await open();
    expect(inspector().getByText("Name").nextElementSibling?.textContent).toBe("Sample");
  });

  it("shows what the things chosen have in common, and changes all of them", async () => {
    const things = [
      footman({ facing: Math.PI / 2 }),
      footman({ number: 2, facing: Math.PI / 2, owner: 1 }),
      // Its type makes it half as large again as the map's file says.
      footman({ number: 3, kind: "doodad", facing: Math.PI / 2, scale: 2, scaleX: 3 }),
    ];
    const editor = await open({ things });
    editor.use("select");
    editor.chosen.choose([1, 2, 3]);
    flushSync();
    inspector().getByRole("heading", { name: "3 selected" });
    const player = await inspector().findByRole("combobox", { name: "Player" });
    expect(player.textContent?.trim()).toBe("Several");
    const box = (name: string) => inspector().getByRole<HTMLInputElement>("textbox", { name });
    expect([box("Facing").value, box("Scale").value]).toEqual(["90", "2"]);
    await fireEvent.input(box("Scale"), { target: { value: "20" } });
    await fireEvent.blur(box("Scale"));
    await waitFor(() => expect(desk.sent).toHaveLength(1));
    // The core leaves out what a thing does not have, such as a unit a scale.
    const values = { scaleX: 10, scaleY: 10, scaleZ: 10 };
    expect(desk.sent).toEqual([["setProperties", { numbers: [1, 2, 3], values }]]);
  });

  it("shows the facing that is set, and steps from there, where the game turns a thing another way", async () => {
    // A wall set to 45 degrees, which the game turns to the nearest quarter.
    const wall = footman({ kind: "doodad", facing: Math.PI / 2, fileFacing: Math.PI / 4 });
    const editor = await open({ things: [wall] });
    editor.use("select");
    editor.chosen.choose([1]);
    flushSync();
    const box = await inspector().findByRole<HTMLInputElement>("textbox", { name: "Facing" });
    expect(box.value).toBe("45");
    await fireEvent.keyDown(box, { key: "ArrowUp" });
    await waitFor(() => expect(desk.sent).toHaveLength(1));
    expect(desk.sent).toEqual([["setProperties", { numbers: [1], values: { facing: 60 } }]]);
  });

  it("gives what is typed to what it was typed for, when the next click chooses another", async () => {
    const editor = await open({
      things: [footman(), footman({ number: 2, x: 200 })],
      regions: [regionMark(), regionMark({ number: 2, name: "Gate", left: 600, right: 900 })],
      answers: { "terrain.setRegion": () => answered(1) },
    });
    const typeInto = async (name: string, text: string) => {
      const box = await inspector().findByRole<HTMLInputElement>("textbox", { name });
      box.focus();
      await fireEvent.input(box, { target: { value: text } });
    };
    // The browser moves the focus once the page has had the press.
    const pressMap = async (x: number, y: number) => {
      desk.press(x, y);
      flushSync();
      (document.activeElement as HTMLElement | null)?.blur();
      desk.release(x, y);
      await waitFor(() => expect(editor.mouse.shows).toBeNull());
    };
    editor.use("select");
    editor.chosen.choose([1]);
    flushSync();
    await typeInto("Facing", "90");
    desk.under.number = 2;
    await pressMap(200, 0);
    expect(editor.chosen.numbers).toEqual([2]);
    expect(desk.sent).toEqual([["setProperties", { numbers: [1], values: { facing: 90 } }]]);
    editor.use("regions");
    editor.chosen.mark = { kind: "region", number: 1 };
    flushSync();
    await typeInto("Name", "North");
    await pressMap(700, 100);
    expect(editor.chosen.region?.number).toBe(2);
    expect(desk.sent.slice(1)).toEqual([["setRegion", { number: 1, name: "North" }]]);
  });

  it("names the player of a unit that the map does not have", async () => {
    const editor = await open({ things: [footman({ owner: 11 })] });
    editor.use("select");
    editor.chosen.choose([1]);
    flushSync();
    const player = await inspector().findByRole("combobox", { name: "Player" });
    expect(player.textContent?.trim()).toBe("Player 12");
  });

  it("marks a region's name that the core refuses", async () => {
    const answers = { "terrain.setRegion": () => refused("markName", "It is taken.") };
    const editor = await open({ answers });
    editor.use("regions");
    flushSync();
    await fireEvent.click(contents().getByRole("treeitem", { name: "Spawn" }));
    const name = () => inspector().getByRole<HTMLInputElement>("textbox", { name: "Name" });
    await fireEvent.input(name(), { target: { value: "Intro" } });
    await fireEvent.keyDown(name(), { key: "Enter" });
    await waitFor(() => expect(name().ariaInvalid).toBe("true"));
    expect([name().value, desk.said]).toEqual(["Intro", ["It is taken."]]);
  });
});

describe("a double click on the map", () => {
  /** Clicks twice with the mouse at a point. */
  const clickTwice = async (x: number, y: number) => {
    desk.move(x, y);
    await new Promise(requestAnimationFrame);
    desk.press(x, y);
    desk.release(x, y);
    await fireEvent.dblClick(map());
  };
  const inName = () =>
    waitFor(() =>
      expect(document.activeElement).toBe(inspector().getByRole("textbox", { name: "Name" })),
    );

  it.each(["select", "regions"] as const)(
    "goes to the values of a region from the outer side of its border too, with %s",
    async (group) => {
      const region = regionMark({ left: 256, bottom: 256, right: 768, top: 768 });
      const editor = await open({ regions: [region] });
      editor.use(group);
      editor.chosen.mark = { kind: "region", number: 1 };
      // 8 outside its left edge a click still takes its border.
      await clickTwice(248, 512);
      expect(editor.chosen.region?.number).toBe(1);
      await inName();
    },
  );

  it("goes to those of a camera from as far away as a click takes it", async () => {
    const editor = await open({ regions: [], cameras: [cameraMark()] });
    editor.view.unitsPerPixel = () => 20;
    editor.use("cameras");
    await clickTwice(200, 0);
    expect(editor.chosen.camera?.number).toBe(1);
    await inName();
  });

  it("does nothing beside what is chosen", async () => {
    const editor = await open({ regions: [regionMark()] });
    editor.use("select");
    editor.chosen.mark = { kind: "region", number: 1 };
    await clickTwice(-600, -600);
    expect(editor.asksValues).toBe(false);
  });
});

it("says nothing of the size and the tileset of a map without terrain", async () => {
  desk = await openTerrain({ scene: { columns: 0, rows: 0, tilesetName: "" } });
  const { facts, page } = terrain(desk.shell, desk.lists);
  const { editor } = page.stage.props as { editor: typeof desk.editor };
  const stop = $effect.root(() => editor.follow());
  await vi.waitFor(() => expect(editor.drawn.scene).toBeTruthy());
  const all = facts?.();
  stop();
  expect(all).toEqual([]);
});
