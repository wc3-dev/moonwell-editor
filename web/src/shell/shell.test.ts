// @vitest-environment jsdom
import { beforeEach, describe, expect, it, vi } from "vitest";
import { connect, type GameDataState } from "../bridge/index.ts";
import { answered, FakeCore, refused } from "../bridge/testing.ts";
import type { Command, Subject } from "../controls/index.ts";
import { EditorShell } from "./shell.svelte.ts";

const loading: GameDataState = {
  folder: "C:\\Warcraft III",
  loaded: false,
  error: null,
  version: 1,
  game: null,
};
const loaded = { ...loading, loaded: true, version: 2 };
const map = { name: "A", path: "A", archive: false, title: null, problems: [] };
const state = { dirty: false, canUndo: false, canRedo: false, parts: {} };

let core: FakeCore;
let answers: Record<string, () => ReturnType<typeof answered>>;

beforeEach(() => {
  answers = {
    "gameData.state": () => answered(loaded),
    "map.current": () => answered(null),
    "map.startup": () => answered(null),
    "map.open": () => answered(map, { event: "map.changed", payload: state }),
  };
  core = new FakeCore(({ command }) => answers[command]?.());
  connect(core);
});

const subject = (...commands: Command[]): Subject => ({
  page: { name: "Page", icon: (() => ({})) as never, view: (() => ({})) as never, props: {} },
  commands,
});
const command = (id: string, ...keys: string[]): Command => ({ id, name: id, keys, run: () => {} });

describe("the start", () => {
  it("opens the map the program was given once the game's data is there", async () => {
    answers["gameData.state"] = () => answered(loading);
    answers["map.startup"] = () => answered("A");
    const shell = new EditorShell(() => []);
    const started = shell.start();
    await vi.waitFor(() => expect(core.names).toEqual(["gameData.state", "map.current"]));
    expect(shell.game.view).toBe("loading");
    expect(shell.command("openFolder").ready?.()).toBe(false);

    core.tell({ event: "gameData.changed", payload: loaded });
    await started;

    expect(shell.map?.info).toEqual(map);
    expect(shell.command("openFolder").ready?.()).toBe(true);
  });

  it("asks for no first map when the core has one open", async () => {
    answers["map.current"] = () => answered({ map, state });
    const shell = new EditorShell(() => []);
    await shell.start();
    expect(shell.map?.info).toEqual(map);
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
    core.tell({ event: "gameData.changed", payload: loaded });
    core.tell({ event: "gameData.changed", payload: loading });
    expect(shell.game.view).toBe("ready");

    const failed = { ...loading, version: 3, error: "No game here." };
    core.tell({ event: "gameData.changed", payload: failed });
    expect(shell.game.view).toBe("failed");
    core.tell({ event: "gameData.changed", payload: { ...loading, version: 4, folder: null } });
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
});

describe("a key", () => {
  it("is the page's before the shell's, and the page's only while a map is open", async () => {
    const own = command("deleteObject", "Delete");
    const save = command("own", "Ctrl+S");
    const shell = new EditorShell(() => [subject(own, save), subject(command("other", "F2"))]);
    expect(shell.commandOf("Delete")).toBeUndefined();
    expect(shell.commandOf("Ctrl+S")?.id).toBe("save");

    await shell.session.open("A");

    expect(shell.commandOf("Delete")).toBe(own);
    expect(shell.commandOf("Ctrl+S")).toBe(save);
    expect(shell.commandOf("F2")).toBeUndefined();
    shell.current = shell.subjects[1];
    expect(shell.commandOf("F2")?.id).toBe("other");
    expect(shell.commandOf("Delete")).toBeUndefined();
  });
});

describe("a message", () => {
  it("shows for a while, a warning longer", () => {
    vi.useFakeTimers();
    const shell = new EditorShell(() => []);
    shell.say("Saved");
    vi.advanceTimersByTime(5000);
    shell.say("Not saved", { warn: true });
    vi.advanceTimersByTime(7000);
    expect(shell.notice).toEqual({ text: "Not saved", warn: true });
    vi.advanceTimersByTime(4000);
    expect(shell.notice).toBeNull();
    vi.useRealTimers();
  });
});
