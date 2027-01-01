/** For the tests of the sound page: a map's sounds at the other end of the bridge, and what plays them. */
import { SvelteMap } from "svelte/reactivity";
import { vi } from "vitest";
import {
  connect,
  type GameSound,
  type ImportedFile,
  type SetSoundsArgs,
  type SoundView,
  type TriggerUses,
} from "../bridge/index.ts";
import { answered, FakeCore, idOf, mapAt, refused } from "../bridge/testing.ts";
import type { Command, OpenMap, Place, Shell } from "../controls/index.ts";
import { showPage } from "../controls/testing.ts";
import { plainOf } from "./files.ts";
import { sounds } from "./index.ts";

export function soundOf(number: number, name: string, more: Partial<SoundView> = {}): SoundView {
  return {
    number,
    name,
    scriptName: `gg_snd_${name}`,
    path: `Sound/${name}.flac`,
    music: false,
    imported: false,
    fromGame: true,
    changed: false,
    looping: false,
    is3D: false,
    stopOutOfRange: false,
    volume: 127,
    fadeIn: 10,
    fadeOut: 10,
    pitch: 1,
    minDistance: 0,
    maxDistance: 10000,
    distanceCutoff: 3000,
    effect: "DefaultEAXON",
    channel: 0,
    ...more,
  };
}

/** What the map names a file by, whatever language or graphics mode that is for. */
const nameOf = (path: string): string => path.replace(/^.*\.w3mod\\/, "");

const importedAt = (path: string): ImportedFile => ({
  path,
  name: nameOf(path),
  mode: "any",
  teen: false,
  locale: "",
  kind: path.endsWith(".txt") ? "text" : "sound",
  size: 1,
});

const game: GameSound[] = [
  { path: "Sound/Horn.flac", label: "HornRow", music: false },
  { path: "Sound/Hint.flac", label: "", music: false },
  { path: "Units/Orc/GruntYes1.ogg", label: "GruntYes", music: false },
  { path: "Sound/Music/War.ogg", label: "War", music: true },
];

/** What plays a sound, in place of the browser's own. */
export class FakeAudio {
  static last: FakeAudio;
  volume = 1;
  playbackRate = 1;
  loop = false;
  preservesPitch = true;
  duration = 4;
  currentTime = 0;
  playing = false;
  onended: (() => void) | null = null;
  ontimeupdate: (() => void) | null = null;

  constructor(readonly src: string) {
    FakeAudio.last = this;
  }

  play(): Promise<void> {
    this.playing = true;
    return Promise.resolve();
  }

  pause(): void {
    this.playing = false;
  }
}

/** The page over a map with sounds, once they show. */
export function showSounds(all: SoundView[], uses: Record<string, TriggerUses> = {}) {
  let list = all;
  let version = 1;
  const imported = ["war3mapImported\\tone.wav", "war3mapImported\\note.txt"];
  const map = new SvelteMap<"open", OpenMap>();
  const open = (path = "A", again = false) => {
    const part = { version, changes: 0 };
    const parts = { sounds: part, triggers: part, imports: part };
    const state = {
      dirty: false,
      canUndo: false,
      canRedo: false,
      title: null,
      options: null,
      parts,
    };
    const info = map.get("open")?.info;
    map.set("open", {
      id: idOf(path),
      info: info?.path === path && !again ? info : mapAt(path),
      state,
    });
  };
  const change = (next: SoundView[]) => {
    list = next;
    version++;
    open();
    return answered();
  };

  const core = new FakeCore(({ command, args }) => {
    const { numbers = [] } = args as { numbers?: number[] };
    switch (command) {
      case "sounds.list":
        return answered({ sounds: list, problem: null });
      case "sounds.game":
        return answered(game);
      case "imports.list":
        return answered({ files: imported.map(importedAt), problem: null });
      case "sounds.file": {
        const { path } = args as { path: string };
        const own = imported.find((file) => plainOf(nameOf(file)) === plainOf(path));
        const known = { format: "flac", milliseconds: 64_830 };
        return answered({ ...known, imported: own !== undefined, path: own ?? path });
      }
      case "sounds.add": {
        const { paths, music } = args as { paths: string[]; music: boolean };
        const added = paths.map((path, at) =>
          soundOf(100 + at, /(\w+)\.\w+$/.exec(path)?.[1] ?? path, { path, music }),
        );
        change([...list, ...added]);
        return answered(added.map(({ number }) => number));
      }
      case "sounds.rename": {
        const { number, name } = args as { number: number; name: string };
        if (list.some((sound) => sound.name === name)) return refused("soundNameTaken", "Taken.");
        return change(list.map((sound) => (sound.number === number ? { ...sound, name } : sound)));
      }
      case "sounds.set": {
        const { numbers: _, ...values } = args as SetSoundsArgs;
        const of = values as Partial<SoundView>;
        return change(
          list.map((sound) =>
            numbers.includes(sound.number) ? { ...sound, ...of, changed: true } : sound,
          ),
        );
      }
      case "sounds.reset":
        return change(
          list.map((sound) =>
            numbers.includes(sound.number) ? { ...sound, changed: false } : sound,
          ),
        );
      case "sounds.remove":
        return change(list.filter(({ number }) => !numbers.includes(number)));
      default:
        return undefined;
    }
  });
  vi.spyOn(core, "read").mockImplementation(async (_, use) => use(new Uint8Array([1])));
  connect(core);

  vi.stubGlobal("Audio", FakeAudio);
  URL.createObjectURL = () => "blob:sound";
  URL.revokeObjectURL = () => {};

  const said: string[] = [];
  const shownTriggers: number[] = [];
  const visited: Place[] = [];
  const chosen: string[] = [];
  const brought: (readonly string[])[] = [];
  const replaced: string[] = [];
  /** What of the map's files is another one now, as an undo or the files' page has it. */
  const moveFile = (path: string, to?: string) => {
    imported.splice(imported.indexOf(path), 1, ...(to === undefined ? [] : [to]));
    change(list);
  };
  open();
  const shell: Shell = {
    get map() {
      return map.get("open") ?? null;
    },
    opening: false,
    problems: [],
    warnings: [],
    facts: [],
    beforeSave: async () => {},
    openMap: async () => {},
    say: (text) => said.push(text),
    keyOf: (command) => ({ undo: "Ctrl Z" })[command] ?? "",
    hasKey: () => false,
    visit: (place) => visited.push(place),
    show: () => {},
    showSettings: () => {},
    shows: () => true,
    unfold: () => {},
    showObject: null,
    showSound: null,
    usedBy: {
      find: async (names) => {
        const found = names.flatMap((name) => uses[name] ?? []);
        return {
          users: found.flatMap(({ users }) => users),
          emptied: found.flatMap(({ emptied }) => emptied),
        };
      },
      show: (trigger) => shownTriggers.push(trigger),
    },
    mapBeside: null,
    importer: {
      bring: async (extensions) => {
        brought.push(extensions);
        imported.push(...chosen);
        change(list);
        return chosen;
      },
      replace: async (path) => {
        replaced.push(path);
        if (!imported.includes(path)) imported.push(path);
        change(list);
        return true;
      },
    },
  };
  const subject = sounds(shell);
  showPage(subject.page);
  return {
    core,
    said,
    visited,
    shownTriggers,
    /** The files that the user chooses when some are imported. */
    chosen,
    /** The kinds of files that were asked for, once for each import. */
    brought,
    /** The files that another was put in the place of. */
    replaced,
    open,
    /** Takes a file from the map. */
    unimport: (path: string) => moveFile(path),
    moveFile,
    /** Goes to a sound from another page. */
    showSound: async (number: number) => subject.showSound?.(number),
    command: (id: string) => subject.commands.find((each) => each.id === id) as Command,
    asked: (message: string) =>
      core.asked
        .filter(({ command }) => command === `sounds.${message}`)
        .map(({ args }) => args as unknown),
  };
}
