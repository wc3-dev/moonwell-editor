// @vitest-environment jsdom
import { cleanup, fireEvent, screen } from "@testing-library/svelte";
import { flushSync } from "svelte";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { CameraMark } from "../bridge/index.ts";
import { answered, refused } from "../bridge/testing.ts";
import { cameraMark, footman, regionMark } from "../mapView/testing.ts";
import { settings } from "../settings/index.ts";
import { areaOutline } from "./choosing.ts";
import { type Desk, type Given, openTerrain, showAreas } from "./desk.svelte.testing.ts";
import { kindsSwitched } from "./layers.ts";

// jsdom has no 2D canvas to make the game's picture on.
vi.mock("./minimap.ts", () => ({ gamePicture: () => new Uint8Array([1, 2, 3]) }));

let desk: Desk;
const open = async (given: Given = {}) => {
  desk = await openTerrain(given);
  return desk;
};
afterEach(() => {
  cleanup();
  desk.stop();
  vi.unstubAllGlobals();
});
const texts = () => desk.editor.notes.map(({ text }) => text);

describe("what is said over the map", () => {
  it("is what keeps it from being drawn", async () => {
    await open();
    // jsdom has no WebGL.
    const noWebGl = "This page cannot draw 3D (WebGL is off), so the map does not show.";
    expect(texts()).toEqual([noWebGl]);
    desk.openAnother();
    expect(texts()).toEqual(["Drawing the map…", noWebGl]);
  });

  it("is why the core could not say what there is to draw", async () => {
    let answer = answered({});
    await open({ answers: { "terrain.changes": () => answer } });
    answer = refused("terrainFile", "The terrain cannot be read.");
    await desk.changed({});
    expect(texts()[0]).toBe("The map could not be drawn: The terrain cannot be read.");
  });
});

describe("the quality of the textures", () => {
  afterEach(() => {
    settings.textureQuality = "high";
  });

  it("is how long their sides are at most, as soon as the user chooses another", async () => {
    await open();
    const sides = vi.spyOn(desk.editor.view, "textureSide", "set");
    for (const quality of ["low", "medium", "high"] as const) {
      settings.textureQuality = quality;
      flushSync();
    }
    expect(sides.mock.calls).toEqual([[512], [1024], [null]]);
  });
});

describe("a graphics card that is lost", () => {
  const failed =
    "The graphics card stopped twice in Definitive Edition, so the map shows in Classic now.";
  const lost = "The graphics card stopped. The map shows again once it is back.";
  const tell = (what: "lost" | "restored") => {
    desk.editor.view.canvas.dispatchEvent(new Event(`webglcontext${what}`));
    flushSync();
  };
  /** What is said of the card alone: jsdom has no WebGL, which is said too. */
  const said = () => texts().filter((text) => text.includes("graphics card"));
  let now = 0;
  beforeEach(async () => {
    now = 1000;
    vi.spyOn(performance, "now").mockImplementation(() => now);
    settings.graphicsMode = "de";
    await open();
  });
  afterEach(() => {
    vi.restoreAllMocks();
    settings.graphicsMode = "de";
  });

  it("is said until it is back, and changes nothing else the first time", () => {
    tell("lost");
    expect(said()).toEqual([lost]);
    const back = vi.spyOn(desk.editor.drawn, "cardBack");
    tell("restored");
    expect(said()).toEqual([]);
    expect(settings.graphicsMode).toBe("de");
    expect(back).toHaveBeenCalledOnce();
  });

  it("has the map show in Classic the second time, until the user chooses another mode", () => {
    tell("lost");
    tell("restored");
    now += 20_000;
    tell("lost");
    expect(settings.graphicsMode).toBe("sd");
    expect(desk.editor.wanted?.mode).toBe("sd");
    tell("restored");
    expect(said()).toEqual([failed]);

    settings.graphicsMode = "de";
    flushSync();
    expect(said()).toEqual([]);
    // It is tried anew: once is chance again.
    now += 20_000;
    tell("lost");
    expect(settings.graphicsMode).toBe("de");
  });

  it("is chance when the last time is long ago, or was in another mode", () => {
    tell("lost");
    now += 200_000;
    tell("lost");
    expect(settings.graphicsMode).toBe("de");
    settings.graphicsMode = "sd";
    flushSync();
    for (let time = 0; time < 2; time++) {
      now += 1000;
      tell("lost");
      tell("restored");
    }
    expect(said()).toEqual([]);
  });

  describe("in Classic, where nothing helps", () => {
    const givenUp =
      "The graphics card stopped three times in Classic, so the map is not drawn any more.";
    const loseThreeTimes = () => {
      settings.graphicsMode = "sd";
      flushSync();
      for (let time = 0; time < 3; time++) {
        tell("lost");
        if (time < 2) tell("restored");
        now += 1000;
      }
    };
    let rests: boolean[];
    beforeEach(() => {
      rests = [];
      vi.spyOn(desk.editor.view, "rests", "set").mockImplementation((is) => rests.push(is));
    });

    it("has the map drawn no more the third time, until the user has it try again", async () => {
      loseThreeTimes();
      expect([said(), rests]).toEqual([[givenUp], [true]]);
      tell("restored");
      expect(said()).toEqual([givenUp]);

      showAreas(desk);
      await fireEvent.click(screen.getByRole("button", { name: "Try again" }));
      expect([said(), rests]).toEqual([[], [true, false]]);
      // It is tried anew.
      tell("lost");
      expect([said(), rests]).toEqual([[lost], [true, false]]);
    });

    it("has it tried again with another map, and in another mode", () => {
      loseThreeTimes();
      desk.openAnother();
      expect(rests).toEqual([true, false]);
      tell("restored");
      loseThreeTimes();
      settings.graphicsMode = "de";
      flushSync();
      expect([rests.at(-1), rests.length]).toEqual([false, 4]);
    });
  });
});

describe("the minimap of a map that is saved", () => {
  const old = (is: boolean) => ({ answers: { "terrain.minimapIsOld": () => answered(is) } });
  const kept = () => desk.sent.filter(([name]) => name === "keepMinimap").map(([, args]) => args);
  const draws = () =>
    vi.spyOn(desk.editor.view, "picture").mockResolvedValue({ width: 1024 } as ImageData);

  it("is drawn anew when the map is another one, with the last edits in it", async () => {
    await open(old(true));
    const picture = draws();
    const caughtUp = vi.spyOn(desk.editor.drawn, "caughtUp");
    await desk.editor.gameMinimap.freshen();
    expect(kept()).toEqual([{ pixels: "AQID" }]);
    expect(caughtUp.mock.invocationCallOrder[0]).toBeLessThan(
      picture.mock.invocationCallOrder[0] ?? 0,
    );
    expect(desk.said).toEqual([]);
  });

  it("stays when the map is as it was saved, and when nothing can be drawn", async () => {
    await open(old(false));
    const picture = draws();
    await desk.editor.gameMinimap.freshen();
    expect(picture).not.toHaveBeenCalled();
    desk.stop();
    await open(old(true));
    // jsdom has no WebGL.
    await desk.editor.gameMinimap.freshen();
    expect(kept()).toEqual([]);
  });

  it("does not hold up a save for good when a file of the map never comes", async () => {
    await open(old(true));
    draws();
    desk.core.read = () => new Promise(() => {});
    void desk.changed({ scene: desk.editor.drawn.scene });
    vi.useFakeTimers({ toFake: ["setTimeout", "clearTimeout"] });
    const goesOn = vi.fn();
    void desk.editor.gameMinimap.freshen().then(goesOn);
    await vi.advanceTimersByTimeAsync(4000);
    expect(goesOn).not.toHaveBeenCalled();
    await vi.advanceTimersByTimeAsync(1100);
    vi.useRealTimers();
    expect(goesOn).toHaveBeenCalledOnce();
    expect(kept()).toEqual([]);
  });

  it("is made again when the map is edited while it is made", async () => {
    await open(old(true));
    const picture = draws();
    picture.mockImplementationOnce(async () => {
      await desk.changed({});
      return { width: 1024 } as ImageData;
    });
    await desk.editor.gameMinimap.freshen();
    expect([picture.mock.calls.length, kept().length]).toEqual([2, 1]);
  });

  it("is not kept for another map that was opened meanwhile", async () => {
    await open(old(true));
    draws().mockImplementationOnce(async () => {
      desk.openAnother();
      return { width: 1024 } as ImageData;
    });
    await desk.editor.gameMinimap.freshen();
    expect(kept()).toEqual([]);
  });

  it("is the save's to complain of when the core refuses", async () => {
    await open({ answers: { "terrain.minimapIsOld": () => refused("terrainFile", "No.") } });
    await expect(desk.editor.gameMinimap.freshen()).resolves.toBeUndefined();
    expect(desk.said).toEqual([]);
  });
});

describe("a group of tools", () => {
  it("lets go of what another works on", async () => {
    const { editor } = await open();
    const { chosen, clip, tools } = editor;
    expect(tools.group).toBe("select");
    chosen.choose([1]);
    editor.toggle("place");
    expect(chosen.numbers).toEqual([1]);
    clip.pasted = { columns: 0, rows: 0, things: [] };
    editor.toggle("regions");
    expect([chosen.numbers, clip.pasting]).toEqual([[], false]);
    chosen.mark = { kind: "region", number: 1 };
    editor.toggle("cameras");
    expect(chosen.mark).toBeNull();
    editor.toggle("cameras");
    expect(tools.group).toBe("select");
  });
});

describe("what is chosen", () => {
  it("is as the map has it after an edit, and gone with it", async () => {
    const { editor } = await open({ things: [footman(), footman({ number: 2 })] });
    const { chosen } = editor;
    editor.use("select");
    chosen.choose([2, 1]);
    await desk.changed({ things: [footman({ number: 2, x: 99 })] });
    expect(chosen.things.map(({ x }) => x)).toEqual([99, 0]);
    await desk.changed({ gone: [2] });
    expect(chosen.numbers).toEqual([1]);
    // An undo brings it back.
    await desk.changed({ things: [footman({ number: 2 })] });
    expect(chosen.numbers).toEqual([2, 1]);

    chosen.mark = { kind: "region", number: 1 };
    await desk.changed({ regions: [regionMark({ name: "Gate" })] });
    expect(chosen.region?.name).toBe("Gate");
    await desk.changed({ regions: [] });
    expect(chosen.mark).toBeNull();
  });

  it("is nothing that does not show, until it shows again", async () => {
    const things = [footman(), footman({ number: 2, kind: "item", typeId: "ratf" })];
    const { editor } = await open({ things });
    const { chosen } = editor;
    const circles = vi.spyOn(editor.view, "choose");
    editor.use("select");
    chosen.choose([1, 2]);
    editor.layers = kindsSwitched(editor.layers, "unit");
    flushSync();
    expect(circles).toHaveBeenLastCalledWith([2], false);
    editor.remove();
    await vi.waitFor(() => expect(desk.sent).toEqual([["remove", { numbers: [2] }]]));
    editor.layers = kindsSwitched(editor.layers, "unit");
    expect(chosen.numbers).toEqual([1, 2]);
  });

  it("is hidden until all is shown again, or another map opens", async () => {
    const things = [footman(), footman({ number: 2 }), footman({ number: 3 })];
    const { editor, openAnother } = await open({ things });
    const { chosen, view } = editor;
    const hides = vi.spyOn(view, "hide");
    const hidden = () => {
      flushSync();
      return [...(hides.mock.calls.at(-1)?.[0] ?? [])];
    };
    chosen.choose([1]);
    editor.things.hide();
    expect([hidden(), chosen.numbers, desk.said]).toEqual([
      [1],
      [],
      ["1 thing hidden. The View menu shows it again."],
    ]);
    editor.things.chooseAll();
    expect(chosen.numbers).toEqual([2, 3]);
    chosen.choose([2]);
    editor.things.hideOthers();
    expect(hidden()).toEqual([1, 3]);
    // What is picked in the contents shows.
    editor.picks.things([3]);
    expect([hidden(), chosen.numbers]).toEqual([[1], [3]]);
    chosen.choose([1, 3]);
    editor.things.showHidden();
    expect([hidden(), chosen.numbers]).toEqual([[], [1, 3]]);
    editor.things.hide();
    openAnother();
    await vi.waitFor(() => expect(editor.drawn.ready).toBe(true));
    expect(hidden()).toEqual([]);
  });

  it("is let go when another map opens", async () => {
    const { editor, openAnother } = await open();
    const { chosen, tools } = editor;
    chosen.choose([1]);
    chosen.area = { left: 0, bottom: 0, right: 1, top: 1 };
    chosen.mark = { kind: "region", number: 1 };
    tools.group = "place";
    tools.placing = { kind: "unit", typeId: "h000", owner: 0 };
    editor.dialog = "heights";
    openAnother();
    await vi.waitFor(() => expect(editor.drawn.ready).toBe(true));
    expect([chosen.numbers, chosen.area, chosen.mark]).toEqual([[], null, null]);
    expect([tools.group, tools.placing.typeId, editor.dialog]).toEqual(["place", "", null]);
  });

  it("stays with the tools that can work on it, and is let go with others", async () => {
    const { editor } = await open();
    const { chosen } = editor;
    editor.use("select");
    chosen.choose([1]);
    chosen.mark = { kind: "region", number: 1 };
    expect(chosen.numbers).toEqual([]);
    for (const group of ["move", "regions", "select"] as const) editor.use(group);
    expect(chosen.region?.number).toBe(1);
    editor.use("cameras");
    expect(chosen.mark).toBeNull();
    chosen.mark = { kind: "camera", number: 1 };
    editor.use("move");
    chosen.choose([1]);
    expect(chosen.mark).toBeNull();
    editor.use("place");
    expect(chosen.numbers).toEqual([1]);
  });

  it("goes last with Esc, after what is pasted or dragged and the tools in hand", async () => {
    const { editor, move, press } = await open();
    const { chosen, clip, tools } = editor;
    editor.use("place");
    tools.placing = { kind: "unit", typeId: "hfoo", owner: 0 };
    chosen.choose([1]);
    desk.under.number = 1;
    press(0, 0);
    move(50, 0);
    clip.pasted = { columns: 0, rows: 0, things: [] };
    const left = () => [
      clip.pasting,
      editor.mouse.drag !== null,
      tools.group,
      chosen.numbers.length,
    ];
    editor.letGo();
    expect(left()).toEqual([false, true, "place", 1]);
    editor.letGo();
    expect(left()).toEqual([false, false, "place", 1]);
    expect(tools.placing.typeId).toBe("hfoo");
    // What a click places goes before the tool does, and is not there again with it.
    editor.letGo();
    expect(left()).toEqual([false, false, "place", 1]);
    expect(tools.placing).toEqual({ kind: "unit", typeId: "", owner: 0 });
    editor.letGo();
    expect(left()).toEqual([false, false, "select", 1]);
    editor.letGo();
    expect(left()).toEqual([false, false, "select", 0]);
  });

  it("is what the line at the foot names, and what the view looks at", async () => {
    const things = [footman({ x: -300 }), footman({ number: 2, x: 300 })];
    const { editor } = await open({ things, cameras: [cameraMark({ x: 64, y: 64 })] });
    const { chosen, view } = editor;
    editor.mouse.over = { what: "ground", x: 1, y: 2, z: 3 };
    expect(editor.named?.text).toBe("Point 1, 2, 3");
    editor.look();
    expect([view.camera.x, view.camera.y]).toEqual([1, 2]);
    editor.mouse.over = { what: "mark", mark: { kind: "camera", number: 1 } };
    expect(editor.named?.text).toBe("Intro · gg_cam_Intro");
    editor.look();
    expect(view.camera.x).toBe(64);
    chosen.choose([1]);
    expect(editor.named).toMatchObject({
      text: "Footman · hfoo · gg_unit_hfoo_0001",
      owner: "Player 1",
    });
    chosen.choose([1, 2]);
    expect(editor.named?.text).toBe("2 selected");
    editor.look();
    expect(view.camera.x).toBe(0);
  });

  /** Leaves the page for another, and comes back. Gives what leaves it again. */
  const away = () => {
    desk.stop();
    const stop = $effect.root(() => desk.editor.follow());
    flushSync();
    return stop;
  };

  it("is seen from where the view was once the user is back from another page", async () => {
    await open();
    const { view } = desk.editor;
    view.fly({ ...view.camera, z: 800, distance: 1000, pitch: 0 });
    const before = view.eye;
    const stop = away();
    const now = view.eye;
    stop();
    expect(now).toEqual(before);
  });

  it("is looked through still, with the view locked, once the user is back from another page", async () => {
    await open({ cameras: [cameraMark({ distance: 1200 })] });
    const { chosen, lookThrough, sight, view } = desk.editor;
    sight.locked = true;
    flushSync();
    chosen.mark = { kind: "camera", number: 1 };
    lookThrough();
    const stop = away();
    const [{ distance }, looks] = [view.camera, desk.editor.looksThrough];
    stop();
    expect([distance, looks]).toEqual([1200, true]);
  });

  it("has no bars any more once the camera looked through is another, or gone", async () => {
    const camera = cameraMark({ x: 128, y: 64 });
    const { editor } = await open({ cameras: [camera] });
    editor.chosen.mark = { kind: "camera", number: 1 };
    editor.lookThrough();
    const looksAt = async (...cameras: CameraMark[]) => {
      await desk.changed({ cameras });
      return editor.looksThrough;
    };
    // Its name is nothing that shows.
    expect(await looksAt({ ...camera, name: "Outro" })).toBe(true);
    for (const change of [{ x: 640 }, { z: 200 }, { distance: 3000 }, { angleOfAttack: 310 }]) {
      expect(await looksAt({ ...camera, ...change })).toBe(false);
    }
    // An undo brings it back.
    expect(await looksAt(camera)).toBe(true);
    expect(await looksAt()).toBe(false);
  });

  it("has no bars any more once the view has gone straight up", async () => {
    const { editor } = await open({ cameras: [cameraMark({ z: 900, angleOfAttack: 350 })] });
    editor.chosen.mark = { kind: "camera", number: 1 };
    editor.lookThrough();
    expect(editor.looksThrough).toBe(true);
    editor.view.fly({ ...editor.view.camera, z: editor.view.camera.z + 100 });
    expect(editor.looksThrough).toBe(false);
  });

  it("is circled or marked, and not what is under the mouse", async () => {
    const { editor } = await open({ things: [footman(), footman({ number: 2 })] });
    const [circles, marks] = [vi.spyOn(editor.view, "choose"), vi.spyOn(editor.view, "mark")];
    editor.mouse.over = { what: "thing", number: 1 };
    editor.chosen.choose([2]);
    flushSync();
    expect(circles.mock.calls).toEqual([[[2], false]]);
    editor.picks.mark({ kind: "region", number: 1 });
    flushSync();
    expect(marks).toHaveBeenLastCalledWith([{ kind: "region", number: 1 }]);
  });
});

describe("what is picked in a list", () => {
  it("is chosen with the tools that can move it, and shows when its kind was hidden", async () => {
    const { editor } = await open({ things: [footman(), footman({ number: 2, kind: "item" })] });
    const { chosen, tools } = editor;
    editor.layers = { ...kindsSwitched(editor.layers, "item"), cameras: false };
    editor.use("cliffs");
    editor.picks.things([2]);
    expect([tools.group, chosen.numbers, editor.layers.kinds.has("item")]).toEqual([
      "select",
      [2],
      true,
    ]);
    editor.picks.mark({ kind: "camera", number: 1 });
    expect([tools.group, chosen.numbers, chosen.camera?.number]).toEqual(["select", [], 1]);
    expect(editor.layers.cameras).toBe(true);
    editor.use("water");
    editor.picks.mark({ kind: "region", number: 1 });
    expect([tools.group, chosen.region?.number]).toEqual(["regions", 1]);
    // Things are placed and chosen with the same tools.
    editor.use("place");
    editor.picks.things([1]);
    expect([tools.group, chosen.numbers]).toEqual(["place", [1]]);
  });
});

describe("the pathing", () => {
  it("is got the first time it is to show", async () => {
    const { editor, core } = await open();
    const paint = vi.spyOn(editor.view, "setPathing").mockImplementation(() => {});
    const reads = () => vi.mocked(core.read).mock.calls.map(([address]) => address);
    expect(reads()).not.toContain("/terrain/pathing");
    editor.layers = { ...editor.layers, pathing: "ground" };
    await vi.waitFor(() => expect(paint).toHaveBeenCalledOnce());
    expect(reads()).toContain("/terrain/pathing");
    expect(editor.view.layers.pathing).toBe("ground");
  });
});

describe("a piece of the ground that is chosen", () => {
  const choose = async () => {
    const { editor } = await open();
    editor.use("selectArea");
    desk.press(-256, -256);
    desk.move(256, 256);
    desk.release(256, 256);
    return editor;
  };

  it("stays where it is when the map gets tiles at its left, and is let go of when it goes", async () => {
    const { chosen, drawn } = await choose();
    const outline = () => drawn.scene && chosen.area && areaOutline(drawn.scene, chosen.area);
    const before = outline();
    const { scene } = drawn;
    // 16 tiles more at the left, as Map Size makes them.
    const wider = scene && { ...scene, columns: 33, left: scene.left - 16 * 128 };
    await desk.changed({ scene: wider });
    expect(outline()).toEqual(before);
    await desk.changed({ scene });
    expect(outline()).toEqual(before);
    // Without the tiles up to 128, and then without all it was on.
    await desk.changed({ scene: scene && { ...scene, left: 128 } });
    expect(chosen.area).toEqual({ left: 0, bottom: 6, right: 1, top: 10 });
    await desk.changed({ scene: scene && { ...scene, left: 512 } });
    expect(chosen.area).toBeNull();
  });

  it("is what the view goes to", async () => {
    const editor = await choose();
    const frame = vi.spyOn(editor.view, "frame");
    editor.look();
    const area = { left: -256, bottom: -256, right: 256, top: 256 };
    expect(frame.mock.lastCall?.[0]).toEqual(area);
  });
});

describe("a region or camera that is chosen", () => {
  it("is what the line at the foot of the map names", async () => {
    const { editor } = await open({ regions: [regionMark(), regionMark({ number: 2 })] });
    const { chosen } = editor;
    await desk.hover(0);
    expect(editor.named?.text).toMatch(/^Point/);
    chosen.mark = { kind: "region", number: 1 };
    expect(editor.named?.text).toMatch(/^Spawn/);
    chosen.chooseRegions([1, 2]);
    expect(editor.named?.text).toBe("2 regions");
    chosen.mark = { kind: "camera", number: 1 };
    expect(editor.named?.text).toMatch(/^Intro/);
  });

  it("is let go of while those do not show", async () => {
    const { editor } = await open();
    for (const [kind, layer] of [
      ["region", "regions"],
      ["camera", "cameras"],
    ] as const) {
      editor.chosen.mark = { kind, number: 1 };
      editor.layers = { ...editor.layers, [layer]: false };
      flushSync();
      editor.remove();
      expect([editor.chosen.mark, desk.sent]).toEqual([null, []]);
      editor.layers = { ...editor.layers, [layer]: true };
      expect(editor.chosen.mark).toEqual({ kind, number: 1 });
    }
  });

  it("ends a paste when it is picked in the contents", async () => {
    const { editor } = await open();
    const { clip, picks } = editor;
    for (const pick of [
      () => picks.mark({ kind: "region", number: 1 }),
      () => picks.regions([]),
      () => picks.mark({ kind: "camera", number: 1 }),
    ]) {
      clip.pasted = { columns: 0, rows: 0, things: [footman()] };
      pick();
      expect(clip.pasting).toBe(false);
    }
  });

  it("shows once it is made, though its kind was hidden", async () => {
    const { editor } = await open({ answers: { "terrain.setCamera": () => answered(1) } });
    editor.layers = { ...editor.layers, cameras: false };
    await editor.marks.newCamera();
    expect([editor.layers.cameras, editor.chosen.camera?.number]).toEqual([true, 1]);
  });
});

describe("the things under a still mouse", () => {
  it("are looked for once the view stands still, and after a drag", async () => {
    const { editor, hover, move, press, release, under } = await open();
    const { mouse, view } = editor;
    const frame = () => new Promise(requestAnimationFrame);
    await hover(0);
    const looks = vi.spyOn(view, "under");
    // As a flight does, the view moves with each frame.
    for (let step = 1; step <= 5; step++) {
      view.move({ ...view.camera, x: step * 10 });
      await frame();
    }
    expect(looks).not.toHaveBeenCalled();
    await frame();
    expect(looks).toHaveBeenCalledOnce();

    editor.use("select");
    press(500, 500);
    move(600, 600);
    under.number = 1;
    release(600, 600);
    await frame();
    expect(mouse.over).toEqual({ what: "thing", number: 1 });
  });
});
