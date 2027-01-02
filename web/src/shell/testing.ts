/** For the shell's tests: its window over a core that answers what the test says. */
import { fireEvent, render, waitFor } from "@testing-library/svelte";
import { flushSync } from "svelte";
import { vi } from "vitest";
import { connect, type GameDataState, type MapState } from "../bridge/index.ts";
import { answered, FakeCore, mapAt } from "../bridge/testing.ts";
import {
  type Command,
  type Console,
  type PageSubject,
  type Shell,
  type Subject,
  view,
} from "../controls/index.ts";
import { startSettings } from "../settings/index.ts";
import { useFolder } from "../settings/testing.ts";
import { EditorShell } from "./shell.svelte.ts";
import Window from "./Window.svelte";

type Answer = ReturnType<typeof answered>;
export type Answers = Record<string, (args: never) => Answer>;

/** The game's data once it has loaded. */
export const game: GameDataState = {
  folder: "C:\\Warcraft III",
  loaded: true,
  next: null,
  error: null,
  version: 2,
  game: "3.0.1.24371",
};
export const about = { version: "1.2.3", dotNet: "10.0.1", browser: null, hasLog: true };

export const stateOf = (version: number, dirty = false): MapState => ({
  dirty,
  canUndo: dirty,
  canRedo: false,
  title: null,
  options: null,
  parts: { objects: { version, changes: dirty ? 1 : 0 } },
});
/** What the core tells when the map has changed. */
export const changed = (state: MapState) => ({ event: "map.changed", payload: state });

/** A core with the game's data and no map, that opens any map, but for what the test answers. The page is connected. */
export function aCore(own: Answers = {}): { core: FakeCore; answers: Answers } {
  let version = 0;
  const answers: Answers = {
    "gameData.state": () => answered(game),
    "window.state": () => answered(null),
    "window.about": () => answered(about),
    "settings.recentMaps": () => answered([]),
    "settings.write": () => answered(),
    "settings.keep": () => answered(),
    "settings.keepInList": () => answered(),
    "updates.look": () => answered(null),
    "map.current": () => answered(null),
    "map.startup": () => answered(null),
    "map.open": ({ path }: { path: string }) => answered(mapAt(path), changed(stateOf(++version))),
    "map.show": () => answered({ readAgain: null, note: "" }, changed(stateOf(++version))),
    "map.close": () => answered(),
    ...own,
  };
  const core = new FakeCore(({ command, args }) => answers[command]?.(args as never));
  connect(core);
  return { core, answers };
}

/** What a core was asked by a command, in order. */
export const askedOf = (core: FakeCore, command: string) =>
  core.asked.filter((each) => each.command === command).map(({ args }) => args);

export const command = (id: string, ...keys: string[]): Command => ({
  id,
  name: `Does ${id}`,
  keys,
  run: vi.fn(),
});

const nothing = (() => ({})) as never;

/** A subject with an empty page. */
export function aSubject(id: string, name: string, ...commands: Command[]): PageSubject {
  return { page: { id, name, icon: nothing, stage: view(nothing, {}) }, commands };
}

export type Folder = NonNullable<Parameters<typeof useFolder>[0]>;

/** What the core answers when a page asks for the user's files. */
function filesOf({ settings = null, hotkeys = null, state = null, themes = {} }: Folder) {
  const files = Object.entries(themes).map(([id, text]) => ({ file: `themes/${id}.json`, text }));
  return { folder: "C:\\.moonwell", settings, hotkeys, state, themes: files, unreadable: [] };
}

/**
 * The window with two pages, or those of the subjects given, once it has asked the core where things stand. The alpha notice is
 * off, but for `folder`.
 */
export async function showWindow(
  own: Answers = {},
  folder: Folder = { settings: '{"editor.alphaNotice": false}' },
  subjects: Subject[] | ((shell: Shell) => Subject[]) = [
    aSubject("showTerrain", "Terrain Editor"),
    aSubject("showObjects", "Object Editor"),
  ],
  console?: Console,
) {
  const { core, answers } = aCore({ "settings.files": () => answered(filesOf(folder)), ...own });
  useFolder();
  await startSettings();
  const made = typeof subjects === "function" ? subjects : () => subjects;
  const shell = new EditorShell(made, console && (() => console));
  const started = shell.start();
  render(Window, { shell });
  await waitFor(() => {
    if (!core.names.includes("map.current")) throw new Error("It has not started.");
  });
  if (!own["gameData.state"]) await started;
  flushSync();
  const asked = (command: string) => askedOf(core, command);
  /** What the page wrote in a file of the user's, in order. */
  const written = (file: string) =>
    (asked("settings.write") as { file: string; text: string }[])
      .filter((each) => each.file === file)
      .map((each) => JSON.parse(each.text));
  return { core, answers, shell, asked, written };
}

/** Presses a key where the focus is. */
export function press(key: string, more: KeyboardEventInit = {}): Promise<boolean> {
  return fireEvent.keyDown(document.activeElement ?? document.body, { key, ...more });
}
