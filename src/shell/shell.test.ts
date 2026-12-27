// @vitest-environment jsdom
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { GameDataState } from "../bridge/index.ts";
import { answered, type FakeCore, mapAt, refused } from "../bridge/testing.ts";
import { type Command, type Picked, type Place, type Subject, typing } from "../controls/index.ts";
import { hotkeyIds, settings } from "../settings/index.ts";
import { useFolder } from "../settings/testing.ts";
import { EditorShell } from "./shell.svelte.ts";
import {
  type Answers,
  aCore,
  aSubject,
  askedOf,
  changed,
  command,
  game as loaded,
  stateOf,
} from "./testing.ts";

const loading: GameDataState = { ...loaded, loaded: false, version: 1, game: null };
const map = mapAt("A");

let core: FakeCore;
let answers: Answers;

beforeEach(() => {
  ({ core, answers } = aCore());
  useFolder();
});

const tellGame = (state: GameDataState) => core.tell({ event: "gameData.changed", payload: state });

describe("the start", () => {
  it("opens the map the program was given once the game's data is there", async () => {
    answers["gameData.state"] = () => answered(loading);
    answers["map.startup"] = () => answered("A");
    const shell = new EditorShell(() => []);
    const started = shell.start();
    await vi.waitFor(() => expect(core.names.at(-1)).toBe("map.current"));
    expect(shell.game.view).toBe("loading");
    expect(shell.canOpen).toBe(false);

    tellGame(loaded);
    await started;

    expect(shell.map?.info).toEqual(map);
    expect(shell.canOpen).toBe(true);
  });

  it("asks for no first map when the core has one open", async () => {
    answers["map.current"] = () => answered({ map, state: stateOf(3, true) });
    const shell = new EditorShell(() => []);
    await shell.start();
    expect(shell.map).toEqual({ info: map, state: stateOf(3, true) });
    expect(core.names).not.toContain("map.startup");
  });

  it("says why the core could not be asked", async () => {
    answers["gameData.state"] = () => refused("failed", "Broken.");
    const shell = new EditorShell(() => []);
    await shell.start();
    expect(shell.problem).toBe("Broken.");
  });
});

describe("the game's data", () => {
  it("is as the core said last, whatever order it comes in", async () => {
    const shell = new EditorShell(() => []);
    tellGame(loaded);
    tellGame(loading);
    expect(shell.game.view).toBe("ready");

    tellGame({ ...loading, version: 3, error: "No game here." });
    expect(shell.game.view).toBe("failed");
    tellGame({ ...loading, version: 4, folder: null });
    expect(shell.game.view).toBe("missing");
  });

  it("comes from a folder the user can choose", async () => {
    const shell = new EditorShell(() => []);
    answers["gameData.choose"] = () => refused("noDialogs", "No window.");
    await shell.game.choose();
    expect(shell.game.problem).toBe("No window.");
    answers["gameData.choose"] = () => answered(loading);
    await shell.game.choose();
    expect(shell.game.problem).toBe("");
    expect(shell.game.view).toBe("loading");
  });

  describe("of a folder the user chose", () => {
    const other = { ...loading, folder: "D:\\War3", version: 3 };
    let shell: EditorShell;

    beforeEach(async () => {
      shell = new EditorShell(() => []);
      tellGame(loaded);
      answers["gameData.choose"] = () => answered(other);
      await shell.game.choose();
    });

    it("is in the settings once it has loaded, and not before", () => {
      expect(settings.gameFolder).toBeNull();
      tellGame({ ...other, loaded: true, version: 4 });
      expect(settings.gameFolder).toBe("D:\\War3");
    });

    it("is not in the settings when it could not be loaded, nor is a later one the core took", () => {
      tellGame({ ...other, error: "No storage here", version: 4 });
      tellGame({ ...loaded, folder: "E:\\Elsewhere", version: 5 });
      expect(settings.gameFolder).toBeNull();
    });
  });

  it("is in the settings too when it has loaded before the core answers", async () => {
    const shell = new EditorShell(() => []);
    const other = { ...loading, folder: "D:\\Warcraft III", version: 5 };
    answers["gameData.choose"] = () => {
      tellGame({ ...other, loaded: true, version: 6 });
      return answered(other);
    };
    await shell.game.choose();
    expect(settings.gameFolder).toBe("D:\\Warcraft III");
    // A later one that the user did not choose is not.
    tellGame({ ...other, folder: "E:\\Other", loaded: true, version: 7 });
    expect(settings.gameFolder).toBe("D:\\Warcraft III");
  });

  it("stays, and the settings with it, when the user chooses none", async () => {
    const shell = new EditorShell(() => []);
    tellGame(loaded);
    answers["gameData.choose"] = () => answered(loaded);
    await shell.game.choose();
    tellGame({ ...loaded, version: 3 });
    expect(settings.gameFolder).toBeNull();
  });

  it("is needed to show the map with", async () => {
    const shell = new EditorShell(() => [aSubject("showTerrain", "Terrain Editor")]);
    await shell.start();
    await shell.session.open("A");
    expect(shell.page?.name).toBe("Terrain Editor");
    tellGame({ ...loading, version: 3, error: "No game here." });
    expect(shell.page).toBeNull();
    tellGame({ ...loading, version: 4 });
    expect(shell.page?.name).toBe("Terrain Editor");
  });
});

describe("the maps opened last", () => {
  it("have each once, whatever its letters, and not the open one", async () => {
    const shell = new EditorShell(() => []);
    const known = ["C:\\Maps\\a.w3x", "C:\\Maps\\b.w3x"];
    answers["settings.recentMaps"] = () =>
      answered(known.map((path) => ({ path, found: true, archive: true })));
    await shell.recent.load();
    await shell.session.open("c:\\maps\\A.w3x");
    expect(shell.recent.maps?.map(({ path }) => path)).toEqual([
      "c:\\maps\\A.w3x",
      "C:\\Maps\\b.w3x",
    ]);
    await shell.session.open("C:\\Maps\\A.W3X");
    const names = shell.menuOf("file").flatMap((item) => (item === "line" ? [] : item.name));
    expect(names.filter((name) => /^[ab](\.w3x)?$/i.test(name))).toHaveLength(1);
    for (let at = 0; at < 12; at++) await shell.session.open(`D:\\${at}`);
    expect(shell.recent.maps).toHaveLength(10);
  });
});

describe("the commands", () => {
  const own = command("deleteObject", "Delete");
  // These have a key of the shell's too: one comes before its command in the schema of hotkeys.json, one after.
  const before = command("copyObject", "Ctrl+,");
  const after = command("nextGrid", "Ctrl+S");
  const other = command("fieldIds", "F2");
  let shell: EditorShell;

  beforeEach(async () => {
    shell = new EditorShell(() => [
      aSubject("showTerrain", "Terrain Editor", own, after, before),
      aSubject("showObjects", "Object Editor", other),
    ]);
    await shell.start();
  });
  const offered = () => shell.offers().map(({ id }) => id);

  it("of a page have their keys only while it shows", async () => {
    expect(shell.commandOf("Delete")).toBeUndefined();

    await shell.session.open("A");

    expect(shell.commandOf("Delete")).toBe(own);
    expect(shell.commandOf("F2")).toBeUndefined();
    void shell.command("showObjects").run();
    expect(shell.commandOf("F2")).toBe(other);
    expect(shell.commandOf("Delete")).toBeUndefined();
  });

  it("that show another page send what is typed on this one first", async () => {
    await shell.session.open("A");
    const typed: (string | undefined)[] = [];
    const stop = typing(() => typed.push(shell.page?.name));
    void shell.command("showObjects").run();
    shell.show("showObjects");
    shell.show("showTerrain");
    stop();
    expect(typed).toEqual(["Terrain Editor", "Object Editor"]);
  });

  it("have a key in the order of the schema of hotkeys.json", async () => {
    expect(shell.commandOf("Ctrl+,")?.id).toBe("settings");
    await shell.session.open("A");
    expect(shell.commandOf("Ctrl+,")).toBe(before);
    expect(shell.commandOf("Ctrl+S")?.id).toBe("save");
  });

  it("have the keys the user gives them", () => {
    useFolder({ hotkeys: '{"save": ["F5"], "showObjects": ["Ctrl+3"]}' });
    expect(shell.commandOf("Ctrl+S")).toBeUndefined();
    expect(shell.commandOf("F5")?.id).toBe("save");
    expect(shell.commandOf("Ctrl+3")?.id).toBe("showObjects");
    expect([shell.keyOf("save"), shell.keyOf("showTerrain")]).toEqual(["F5", ""]);
    expect(shell.nameWithKey("save")).toBe("Save Map (F5)");
    expect(shell.nameWithKey("showTerrain")).toBe("Show the Terrain Editor");
  });

  it("are offered when they can run where the user is", async () => {
    expect(offered()).toEqual([
      ...["settings", "showHotkeys", "newMap", "openArchive", "openFolder", "about"],
    ]);
    await shell.session.open("A");
    expect(offered()).toEqual([
      ...["save", "saveAs", "undo", "redo", "copyObject", "deleteObject", "nextGrid"],
      ...["stageOnly", "settings", "showHotkeys", "newMap", "openArchive", "openFolder"],
      ...["reload", "about", "showObjects", "nextPage", "previousPage"],
    ]);
  });

  it("name another that a key stands for too, where only one of them can run", () => {
    const rivals = () =>
      shell.everyCommand.flatMap((command: Command) => {
        const rival = shell.rivalOf(command);
        return rival ? [`${command.id} ${rival.id}`] : [];
      });
    expect(rivals()).toEqual([
      "save nextGrid",
      "copyObject settings",
      "nextGrid save",
      "settings copyObject",
    ]);
    // Two pages do not show at once.
    useFolder({ hotkeys: '{"fieldIds": ["Delete"], "copyObject": [], "nextGrid": []}' });
    expect(rivals()).toEqual([]);
  });

  it("of the shell are all in the schema of hotkeys.json", () => {
    expect(shell.commands.filter(({ id }) => !hotkeyIds.includes(id))).toEqual([]);
  });
});

describe("a page", () => {
  const terrain = aSubject("showTerrain", "Terrain Editor");
  const objects = aSubject("showObjects", "Object Editor");
  const on = async (...subjects: Subject[]) => {
    const shell = new EditorShell(() => subjects);
    await shell.start();
    await shell.session.open("A");
    return shell;
  };

  it("is shown for another", async () => {
    const shell = await on(terrain, objects);
    shell.show("showObjects");
    expect(shell.page?.name).toBe("Object Editor");
    shell.show("showNothing");
    expect(shell.page?.name).toBe("Object Editor");
  });

  it("follows another in turn, but for one with nothing to show", async () => {
    const empty = aSubject("showScripts", "Script Editor");
    empty.page.empty = () => "No script is open";
    const shell = await on(terrain, empty, objects);
    const after = (id: string) => {
      void shell.command(id).run();
      return shell.page?.name;
    };
    expect(["nextPage", "nextPage", "previousPage"].map(after)).toEqual([
      ...["Object Editor", "Terrain Editor", "Object Editor"],
    ]);
  });

  it("goes to an object on the page that has them, if there is one", async () => {
    expect((await on(terrain)).showObject).toBeNull();
    const showObject = vi.fn();
    const shell = await on(terrain, { ...objects, showObject });
    shell.showObject?.("unit", "hfoo");
    expect(shell.page?.name).toBe("Object Editor");
    expect(showObject).toHaveBeenCalledWith("unit", "hfoo");
  });

  it("goes to a trigger that uses something on the map, on the page that has them", async () => {
    expect((await on(terrain)).usedBy).toBeNull();
    const usedBy = { find: vi.fn(async () => ({ users: [], emptied: [] })), show: vi.fn() };
    const shell = await on(terrain, { ...objects, usedBy });
    await shell.usedBy?.find(["gg_snd_Horn"]);
    expect(usedBy.find).toHaveBeenCalledWith(["gg_snd_Horn"]);
    expect(shell.page?.name).toBe("Terrain Editor");
    shell.usedBy?.show(7);
    expect(shell.page?.name).toBe("Object Editor");
    expect(usedBy.show).toHaveBeenCalledWith(7);
  });

  it("has files brought in without leaving it, if a page can", async () => {
    expect((await on(terrain)).importer).toBeNull();
    const importer = { bring: vi.fn(async () => ["a.wav"]), replace: vi.fn(async () => true) };
    const shell = await on(terrain, { ...objects, importer });
    expect(await shell.importer?.bring([".wav"])).toEqual(["a.wav"]);
    expect(shell.page?.name).toBe("Terrain Editor");
  });

  it("has the user point at the map, and shows again once they did", async () => {
    expect((await on(objects)).pick).toBeNull();
    let point = (_: Picked | null) => {};
    const pick = () =>
      new Promise<Picked | null>((resolve) => {
        point = resolve;
      });
    const shell = await on({ ...terrain, pick }, objects);
    shell.show("showObjects");
    const first = shell.pick?.("point");
    expect(shell.page?.name).toBe("Terrain Editor");
    point({ x: 1, y: 2 });
    expect(await first).toEqual({ x: 1, y: 2 });
    expect(shell.page?.name).toBe("Object Editor");
  });
});

describe("back and forward", () => {
  let shell: EditorShell;
  const place = (key: string): Place => ({ key, name: () => key, note: key, show: vi.fn() });
  const [first, second] = [place("a"), place("b")];

  beforeEach(async () => {
    shell = new EditorShell(() => [
      aSubject("showTerrain", "Terrain Editor"),
      aSubject("showObjects", "Object Editor"),
    ]);
    await shell.start();
    await shell.session.open("A");
    shell.visit(first);
    shell.current = shell.subjects[1];
    shell.visit(second);
  });

  it("show a place again on the page it was seen on", () => {
    void shell.command("back").run();
    expect(first.show).toHaveBeenCalledOnce();
    expect(shell.page?.name).toBe("Terrain Editor");
    expect(shell.command("back").ready?.()).toBe(false);

    void shell.command("forward").run();
    expect(second.show).toHaveBeenCalledOnce();
    expect(shell.page?.name).toBe("Object Editor");
    expect(shell.command("forward").ready?.()).toBe(false);
  });

  it("start anew in another map, and stay when it is read again", async () => {
    answers["map.reload"] = () => answered(map, changed(stateOf(9)));
    await shell.session.reloadAnyway();
    expect(shell.command("back").ready?.()).toBe(true);
    await shell.session.open("B");
    expect(shell.command("back").ready?.()).toBe(false);
  });
});

describe("what a subject asks of another page", () => {
  const terrain = aSubject("showTerrain", "Terrain Editor");
  const triggers = aSubject("showTriggers", "Trigger Editor");
  let shell: EditorShell;

  beforeEach(async () => {
    delete terrain.pick;
    shell = new EditorShell(() => [terrain, triggers]);
    await shell.start();
    await shell.session.open("A");
    shell.show("showTriggers");
  });

  it("is that it shows", () => {
    expect(shell.page).toBe(triggers.page);
    shell.show("showNothing");
    expect(shell.page).toBe(triggers.page);
  });

  it("is something the user points at on the map, whose page shows meanwhile", async () => {
    expect(shell.pick).toBeNull();
    const picked = { script: "gg_unit_hfoo_0001" };
    terrain.pick = vi.fn(async () => {
      expect(shell.page).toBe(terrain.page);
      return picked;
    });
    expect(await shell.pick?.("unit")).toBe(picked);
    expect(terrain.pick).toHaveBeenCalledWith("unit");
    expect(shell.page).toBe(triggers.page);
  });

  it("leaves the user on the page they went to instead", async () => {
    const objects = aSubject("showObjects", "Object Editor");
    shell = new EditorShell(() => [triggers, terrain, objects]);
    terrain.pick = async () => {
      shell.current = objects;
      return null;
    };
    expect(await shell.pick?.("unit")).toBeNull();
    expect(shell.current).toBe(objects);
  });
});

describe("a message", () => {
  it("shows for a while, a warning longer, and in the place of the one before", () => {
    vi.useFakeTimers();
    const shell = new EditorShell(() => []);
    shell.say("Saved");
    vi.advanceTimersByTime(5999);
    expect(shell.notice).toEqual({ text: "Saved" });
    shell.say("Not saved", { warn: true });
    vi.advanceTimersByTime(9999);
    expect(shell.notice).toEqual({ text: "Not saved", warn: true });
    vi.advanceTimersByTime(1);
    expect(shell.notice).toBeNull();
    vi.useRealTimers();
  });
});

it("asks the core nothing of a window that is not there", async () => {
  const shell = new EditorShell(() => []);
  await shell.start();
  expect(askedOf(core, "window.state")).toHaveLength(1);
  expect(shell.frame.state).toBeNull();
});
