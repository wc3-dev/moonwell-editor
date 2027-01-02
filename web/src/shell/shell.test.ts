// @vitest-environment jsdom
import { flushSync } from "svelte";
import { SvelteSet } from "svelte/reactivity";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { type GameDataState, inSystemDialog } from "../bridge/index.ts";
import { answered, type FakeCore, mapAt, refused } from "../bridge/testing.ts";
import {
  type Command,
  type PageSubject,
  type Place,
  type Subject,
  typing,
} from "../controls/index.ts";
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
/** Another folder is asked for while the data of the first is in use. */
const next: GameDataState = { ...loaded, next: "D:\\War3", version: 3 };
const map = mapAt("A");

let core: FakeCore;
let answers: Answers;

beforeEach(() => {
  ({ core, answers } = aCore());
  useFolder();
});

const tellGame = (state: GameDataState) => core.tell({ event: "gameData.changed", payload: state });

it("has every subject do what it has to before the map is saved or played", async () => {
  const done: string[] = [];
  const one = (id: string) => ({
    ...aSubject(id, id),
    beforeSave: async () => void done.push(id),
  });
  const shell = new EditorShell(() => [one("terrain"), aSubject("objects", "Objects"), one("ai")]);
  await shell.beforeSave();
  expect(done).toEqual(["terrain", "ai"]);
});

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

  it("opens that map once the dialog that the user has open is closed", async () => {
    answers["gameData.state"] = () => answered(loading);
    answers["map.startup"] = () => answered("A");
    const shell = new EditorShell(() => []);
    const started = shell.start();
    await vi.waitFor(() => expect(core.names.at(-1)).toBe("map.current"));
    let close = () => {};
    const dialog = inSystemDialog(() => new Promise<void>((resolve) => (close = resolve)));

    tellGame(loaded);
    await vi.waitFor(() => expect(core.names).toContain("map.startup"));
    await new Promise((resolve) => setTimeout(resolve));
    expect(shell.map).toBeNull();
    close();
    await Promise.all([dialog, started]);

    expect(shell.map?.info).toEqual(map);
  });

  it("asks for no first map when the core has one open", async () => {
    answers["map.current"] = () => answered({ map, state: stateOf(3, true) });
    const shell = new EditorShell(() => []);
    await shell.start();
    expect(shell.map).toEqual({ id: 1, info: map, state: stateOf(3, true) });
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
    let shell: EditorShell;

    beforeEach(async () => {
      shell = new EditorShell(() => []);
      tellGame(loaded);
      answers["gameData.choose"] = () => answered(next);
      await shell.game.choose();
    });

    it("is in the settings once it has loaded, and not before", () => {
      expect(settings.gameFolder).toBeNull();
      tellGame({ ...loaded, folder: "D:\\War3", version: 4 });
      expect(settings.gameFolder).toBe("D:\\War3");
    });

    it("is not in the settings when it could not be loaded, nor is a later one the core took", () => {
      tellGame({ ...next, error: "No storage here", version: 4 });
      expect(settings.gameFolder).toBeNull();
      tellGame({ ...loaded, folder: "E:\\Elsewhere", version: 5 });
      expect(settings.gameFolder).toBeNull();
    });
  });

  it("is in the settings too when it has loaded before the core answers", async () => {
    const shell = new EditorShell(() => []);
    tellGame(loaded);
    const other = { ...loaded, folder: "D:\\Warcraft III", version: 6 };
    answers["gameData.choose"] = () => {
      tellGame(other);
      return answered({ ...next, next: other.folder, version: 5 });
    };
    await shell.game.choose();
    expect(settings.gameFolder).toBe("D:\\Warcraft III");
    // A later one that the user did not choose is not.
    tellGame({ ...other, folder: "E:\\Other", version: 7 });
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

  it("stays out of the settings when the user chooses none while the data loads", async () => {
    const shell = new EditorShell(() => []);
    tellGame(loading);
    answers["gameData.choose"] = () => {
      // It has loaded while the dialog was open.
      tellGame(loaded);
      return answered(loaded);
    };
    await shell.game.choose();
    expect(settings.gameFolder).toBeNull();
  });

  it("is in the settings when the user chooses the same one again after it failed", async () => {
    const shell = new EditorShell(() => []);
    tellGame({ ...loading, error: "No game here." });
    answers["gameData.choose"] = () => answered({ ...loading, version: 4 });
    await shell.game.choose();
    tellGame({ ...loaded, version: 5 });
    expect(settings.gameFolder).toBe(loaded.folder);
  });

  it("is asked for once, however often that is clicked before the dialog shows", async () => {
    const shell = new EditorShell(() => []);
    tellGame(loaded);
    answers["gameData.choose"] = () => answered(loaded);
    await Promise.all([shell.game.choose(), shell.game.choose(), shell.session.ask("archive")]);
    expect(core.names).toEqual(["gameData.choose"]);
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

  it("stays with the map and the pages while another folder loads, and when that fails", async () => {
    const shell = new EditorShell(() => [aSubject("showTerrain", "Terrain Editor")]);
    await shell.start();
    await shell.session.open("A");

    tellGame(next);
    expect([shell.page?.name, shell.canOpen]).toEqual(["Terrain Editor", true]);
    expect(shell.notice).toBeNull();
    tellGame({ ...next, error: "No game here.", version: 4 });

    expect([shell.page?.name, shell.canOpen]).toEqual(["Terrain Editor", true]);
    expect(shell.notice).toEqual({
      text: "D:\\War3 did not load, so the game data stays as it was: No game here.",
      warn: true,
    });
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
    expect([shell.shows("showObjects"), shell.shows("showTerrain")]).toEqual([true, false]);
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

  it("have a key that the user gave them, though one before them has it out of the box", async () => {
    useFolder({ hotkeys: '{"nextGrid": ["Ctrl+S"]}' });
    expect(shell.commandOf("Ctrl+S")?.id).toBe("save");
    await shell.session.open("A");
    expect(shell.commandOf("Ctrl+S")).toBe(after);
    // Of two that the user gave it, it is the first again.
    useFolder({ hotkeys: '{"nextGrid": ["F9", "Ctrl+S"], "save": ["Ctrl+S"]}' });
    expect(shell.commandOf("Ctrl+S")?.id).toBe("save");
  });

  it("have their keys before what takes the others as something typed", async () => {
    const press = (key: string) => new KeyboardEvent("keydown", { key });
    expect(shell.hasKey(press("Delete"))).toBe(false);
    await shell.session.open("A");
    expect([shell.hasKey(press("Delete")), shell.hasKey(press("k"))]).toEqual([true, false]);
  });

  it("have the keys the user gives them", () => {
    useFolder({ hotkeys: '{"save": ["F5"], "showObjects": ["Ctrl+3"]}' });
    expect(shell.commandOf("Ctrl+S")).toBeUndefined();
    expect(shell.commandOf("F5")?.id).toBe("save");
    expect(shell.commandOf("Ctrl+3")?.id).toBe("showObjects");
    expect([shell.keyOf("save"), shell.keyOf("showTerrain")]).toEqual(["F5", ""]);
    expect(shell.nameWithKey("save")).toBe("Save Map (F5)");
    expect(shell.nameWithKey("showTerrain")).toBe("Show Terrain Editor");
  });

  it("are offered when they can run where the user is", async () => {
    expect(offered()).toEqual([
      ...[
        "settings",
        "showHotkeys",
        "newMap",
        "newCampaign",
        "compositeMap",
        "openArchive",
        "openFolder",
        "openCampaign",
      ],
      ...["openErrorLog", "about"],
    ]);
    await shell.session.open("A");
    expect(offered()).toEqual([
      ...["save", "saveAs", "undo", "redo", "copyObject", "deleteObject", "nextGrid"],
      ...[
        "stageOnly",
        "settings",
        "showHotkeys",
        "newMap",
        "newCampaign",
        "compositeMap",
        "openArchive",
        "openFolder",
        "openCampaign",
      ],
      ...["closeMap", "reload", "openErrorLog", "about", "showObjects", "nextPage", "previousPage"],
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

  it("follows another in turn", async () => {
    const shell = await on(terrain, objects);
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

  it("goes to a sound on the page that has them, if there is one", async () => {
    expect((await on(terrain)).showSound).toBeNull();
    const showSound = vi.fn();
    const shell = await on(terrain, { ...objects, showSound });
    shell.showSound?.(3);
    expect(shell.page?.name).toBe("Object Editor");
    expect(showSound).toHaveBeenCalledWith(3);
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
    shell.show("showObjects");
    shell.visit(second);
  });

  const behind = () => shell.history.behind.map(({ visit }) => visit.place.name());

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

  it("go to the pages themselves, also where nothing on them is a place", () => {
    shell.subjects.push(aSubject("showScripts", "Script Editor"));
    shell.show("showScripts");
    shell.show("showTerrain");
    expect(behind()).toEqual(["Script Editor", "b", "a"]);
    void shell.command("back").run();
    expect(shell.page?.name).toBe("Script Editor");
    void shell.command("back").run();
    expect(second.show).toHaveBeenCalledOnce();
    expect(shell.page?.name).toBe("Object Editor");
    void shell.command("forward").run();
    void shell.command("forward").run();
    expect(shell.page?.name).toBe("Terrain Editor");
    expect(shell.command("forward").ready?.()).toBe(false);
  });

  it("go to what a page showed as the user came to it by its button", () => {
    const { page } = shell.subjects[0] as PageSubject;
    page.place = () => place("c");
    shell.show("showTerrain");
    shell.show("showObjects");
    expect(behind()).toEqual(["c", "b", "a"]);
  });

  it("go to what a page shows only once the core has answered", () => {
    const there = new SvelteSet<string>();
    const { page } = shell.subjects[0] as PageSubject;
    page.place = () => (there.has("c") ? place("c") : null);
    shell.show("showTerrain");
    flushSync();
    there.add("c");
    flushSync();
    shell.show("showObjects");
    expect(behind()).toEqual(["c", "b", "a"]);
  });

  it("leave out what a page showed when the user is sent there for something else", () => {
    const { page } = shell.subjects[1] as PageSubject;
    page.place = () => place("before");
    const showObject = vi.fn(() => shell.visit(place("asked for")));
    Object.assign(shell.subjects[1] as Subject, { showObject });
    shell.show("showTerrain");
    shell.showObject?.("unit", "hfoo");
    shell.show("showTerrain");
    expect(behind()).toEqual(["asked for", "Terrain Editor", "b", "a"]);
  });

  it("go to the page that showed first after the page was loaded again too", async () => {
    answers["map.current"] = () => answered({ map, state: stateOf(3) });
    const again = new EditorShell(() => [
      aSubject("showTerrain", "Terrain Editor"),
      aSubject("showObjects", "Object Editor"),
    ]);
    await again.start();
    again.show("showObjects");
    expect(again.history.behind.map(({ visit }) => visit.place.key)).toEqual(["showTerrain"]);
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
    delete terrain.mapBeside;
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

  it("is the map, to show beside its own work", () => {
    expect(shell.mapBeside).toBeNull();
    const beside = vi.fn();
    terrain.mapBeside = beside;
    expect(shell.mapBeside).toBe(beside);
    expect(shell.page).toBe(triggers.page);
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

it("keeps the places visited when the map is saved as another one, but not when another is opened", async () => {
  const shell = new EditorShell(() => [aSubject("showTerrain", "Terrain Editor")]);
  await shell.start();
  await shell.session.open("A");
  const place = (key: string): Place => ({ key, name: () => key, note: key, show: vi.fn() });
  shell.visit(place("a"));
  shell.visit(place("b"));
  expect(shell.history.behind).toHaveLength(1);
  answers["map.saveAs"] = () => answered({ map: mapAt("A 2"), note: "" }, changed(stateOf(9)));
  await shell.session.saveAs();
  expect(shell.command("back").ready?.()).toBe(true);
  expect(shell.recent.maps ?? []).toEqual([]);
  await shell.session.open("B");
  expect(shell.command("back").ready?.()).toBe(false);
});

it("has no command of a page while another map opens, in the menus and the palette too", async () => {
  const [edits, everywhere] = [command("deleteObject"), command("importFiles")];
  const inMenu = { ...edits, menu: "edit.2" } as Command;
  const subject = {
    ...aSubject("showTerrain", "Terrain Editor", inMenu),
    everywhere: [everywhere],
  };
  const shell = new EditorShell(() => [subject]);
  await shell.start();
  await shell.session.open("A");
  const off = () => shell.menuOf("edit").map((item) => item !== "line" && item.off);
  const offered = () => shell.offers().map(({ id }) => id);
  expect(off()).toEqual([false, false, false, false]);
  expect(offered()).toEqual(expect.arrayContaining([edits.id, everywhere.id, "undo"]));
  const opening = shell.session.open("B");
  expect(off()).toEqual([true, true, false, true]);
  expect(offered()).not.toEqual(expect.arrayContaining([edits.id]));
  expect(offered()).not.toEqual(expect.arrayContaining([everywhere.id]));
  expect(offered()).toContain("settings");
  await opening;
  expect(offered()).toContain(edits.id);
});
