import {
  errorText,
  FromMap,
  type GameSound,
  type ImportsView,
  part,
  type SetSoundsArgs,
  type SoundFileView,
  type SoundsView,
  type SoundView,
  soundRules,
  type TriggerUses,
} from "../bridge/index.ts";
import { copyText, type MenuItem, type Shell, sendTyped, t } from "../controls/index.ts";
import { clicked, type Held } from "./choosing.ts";
import { foldersOf, isFound, plainOf, type Row, rowsOf } from "./files.ts";
import { Player, type Tuning } from "./player.svelte.ts";

const messages = part("sounds");
const imports = part("imports");

/** Which files the stage shows. */
export type Source = "sounds" | "music" | "imported";

/** Values of a sound that can be set. */
export type NewValues = Omit<SetSoundsArgs, "numbers">;

/** What is asked before sounds are deleted that triggers use. */
export type Deleting = { sounds: SoundView[]; uses: TriggerUses };

/** A path as the sounds have it, where the map's files have backslashes. */
const slashed = (path: string): string => path.replaceAll("\\", "/");

// With no more files than this every folder is open at first.
const few = 200;

const { compare } = new Intl.Collator("en", { numeric: true, sensitivity: "base" });

/** What the page keeps of one map while it is open. */
class Here {
  /** The map's sounds chosen, by their numbers. Either these or files are: there is one selection. */
  numbers = $state.raw<number[]>([]);
  /** The files chosen on the stage, by their paths. */
  paths = $state.raw<string[]>([]);
  /** What the arrow keys and a click with Shift go on from. */
  last = $state.raw<number | string | null>(null);
  /** The file that the stage is to show. */
  shows = $state.raw("");
  source = $state.raw<Source>("sounds");
  /** What the contents are filtered by, and what the stage is. */
  filter = $state("");
  fileFilter = $state("");
  /** The folders that the user opened or closed, by the source and their path. */
  toggled = $state<Record<string, boolean>>({});
  /** The number of the sound that is renamed in the contents; null for none. */
  renaming = $state.raw<number | null>(null);
  deleting = $state.raw<Deleting | null>(null);
}

/** The sound editor: the map's sounds and music, the files that can become one, and playing them. */
export class SoundEditor {
  readonly player = new Player();
  readonly #shell: Shell;
  readonly #list: FromMap<object, SoundsView>;
  readonly #game: FromMap<object, GameSound[]>;
  readonly #imported: FromMap<object, ImportsView>;
  readonly #files: FromMap<{ path: string }, SoundFileView>;
  readonly #uses: FromMap<{ names: string[] }, TriggerUses>;
  // The number of the map's sound that plays; null for a file by itself.
  #played = $state.raw<number | null>(null);

  readonly #path = $derived.by(() => this.#shell.map?.info.path);

  /** What the user has chosen and typed here. Another map starts anew. */
  readonly here: Here = $derived.by(() => {
    void this.#path;
    return new Here();
  });

  readonly #view = $derived.by(() => this.#list.get({}));

  /** The map's sounds and music by their names; null until they are there. */
  readonly all: SoundView[] | null = $derived.by(
    () => this.#view && [...this.#view.sounds].sort((a, b) => compare(a.name, b.name)),
  );

  /** Those of them that the filter finds: the sounds first, and then the music. */
  readonly found: SoundView[] = $derived.by(() => {
    const words = this.here.filter.toLowerCase().split(/\s+/);
    const all = (this.all ?? []).filter(({ name, path }) =>
      words.every((word) => `${name}\n${path}`.toLowerCase().includes(word)),
    );
    return [...all.filter(({ music }) => !music), ...all.filter(({ music }) => music)];
  });

  /** Those that are chosen. */
  readonly sounds: SoundView[] = $derived.by(() =>
    (this.all ?? []).filter(({ number }) => this.here.numbers.includes(number)),
  );

  /** The files chosen: those of the stage, or the ones that the sounds chosen play. */
  readonly paths: string[] = $derived.by(() => {
    const { paths } = this.here;
    return paths.length > 0 ? paths : [...new Set(this.sounds.map(({ path }) => path))];
  });

  /** The files that the stage can show; null until they are there. */
  readonly #offered: GameSound[] | null = $derived.by(() => {
    const { source } = this.here;
    if (source !== "imported") {
      const game = this.#game.get({});
      return game?.filter(({ music }) => music === (source === "music")) ?? null;
    }
    const imported = this.#imported.get({})?.files;
    return (
      imported
        ?.filter(({ kind, size }) => kind === "sound" && size !== null)
        .map(({ path }) => ({ path: slashed(path), label: "", music: false })) ?? null
    );
  });

  /** The rows of the stage; null until they are there. */
  readonly rows: Row[] | null = $derived.by(() => {
    const offered = this.#offered;
    const { fileFilter } = this.here;
    if (!fileFilter.trim()) return offered && rowsOf(offered, this.#isOpen);
    return (
      offered &&
      rowsOf(
        offered.filter((file) => isFound(file, fileFilter.trim())),
        () => true,
      )
    );
  });

  /** What of the game's and the map's files the map's sounds play, by `plainOf` their paths. */
  readonly used: ReadonlySet<string> = $derived.by(
    () => new Set(this.all?.map(({ path }) => plainOf(path))),
  );

  constructor(shell: Shell) {
    this.#shell = shell;
    this.#list = new FromMap(shell, ["sounds"], () => messages.list());
    this.#game = new FromMap(shell, [], () => messages.game());
    this.#imported = new FromMap(shell, ["imports"], () => imports.list());
    this.#files = new FromMap(shell, ["imports"], messages.file);
    this.#uses = new FromMap(
      shell,
      ["sounds", "triggers"],
      async ({ names }) => (await shell.usedBy?.find(names)) ?? { users: [], emptied: [] },
    );
  }

  /** Why the sounds cannot be shown or edited; "" when they can. */
  get problem(): string {
    return this.#list.problem({}) || (this.#view?.problem ?? "");
  }

  /** Whether they can be edited. */
  get editable(): boolean {
    return this.#view !== null && this.#view.problem === null;
  }

  /** Why the files of the stage cannot be shown; "" when they can. */
  get filesProblem(): string {
    return this.here.source === "imported" ? this.#imported.problem({}) : this.#game.problem({});
  }

  /** What a file is; null until it is known. */
  fileOf(path: string): SoundFileView | null {
    return this.#files.get({ path });
  }

  /** The game's own file of a path; undefined when it has none. */
  gameFile(path: string): GameSound | undefined {
    const plain = plainOf(path);
    return this.#game.get({})?.find((file) => plainOf(file.path) === plain);
  }

  /** The triggers that use some of the sounds: null until they are found, or with why they were not. */
  usesOf(sounds: readonly SoundView[]): { found: TriggerUses | null; problem: string } {
    const names = sounds.map(({ scriptName }) => scriptName);
    return { found: this.#uses.get({ names }), problem: this.#uses.problem({ names }) };
  }

  /** Goes to a trigger. */
  readonly showTrigger = (id: number): void => this.#shell.usedBy?.show(id);

  keyOf = (command: string): string => this.#shell.keyOf(command);

  // Choosing.

  /** Chooses one of the map's sounds, or with a key held several. The stage shows its file. */
  readonly pick = (number: number, held?: Held): void => {
    const { here } = this;
    const list = this.found.map((sound) => sound.number);
    const last = typeof here.last === "number" ? here.last : null;
    this.#choose(clicked(list, here.numbers, last, number, held));
    if (!held?.shiftKey) here.last = number;
    if (here.numbers.length === 1) this.#visit(here.numbers[0] ?? number);
  };

  #choose(numbers: number[]): void {
    // What is typed is for the sounds that are chosen still.
    sendTyped();
    const { here } = this;
    here.numbers = numbers;
    here.paths = [];
    const [first] = this.sounds;
    if (first) this.#reveal(first);
  }

  /** A sound is a place to go back to. */
  #visit(number: number): void {
    let name = "";
    this.#shell.visit({
      key: `sounds:${number}`,
      name: () => {
        name = this.all?.find((sound) => sound.number === number)?.name ?? name;
        return name;
      },
      note: "",
      show: () => {
        this.#choose([number]);
        this.here.last = number;
      },
    });
  }

  /** Has the stage show the file of a sound, when the game or the map has it. */
  #reveal({ path, imported }: SoundView): void {
    const { here } = this;
    const file = imported ? { path, music: false } : this.gameFile(path);
    if (!file) return;
    here.source = imported ? "imported" : file.music ? "music" : "sounds";
    this.#open(file.path);
  }

  /** Opens the folders around a file, and has the stage show it. */
  #open(path: string): void {
    for (const folder of foldersOf(path)) this.here.toggled[this.#key(folder)] = true;
    this.here.shows = path;
  }

  /** Chooses a file on the stage, or with a key held several. */
  readonly pickFile = (path: string, held?: Held): void => {
    sendTyped();
    const { here } = this;
    const list = (this.rows ?? []).flatMap((row) => (row.folder ? [] : [row.path]));
    const last = typeof here.last === "string" ? here.last : null;
    here.paths = clicked(list, here.paths, last, path, held);
    here.numbers = [];
    if (!held?.shiftKey) here.last = path;
  };

  /** Shows other files on the stage. */
  readonly showSource = (source: Source): void => {
    this.here.source = source;
    this.here.paths = [];
  };

  /** Goes one step back: what plays stops, or what is chosen is let go. */
  readonly letGo = (): void => {
    if (this.player.path) this.player.stop();
    else {
      sendTyped();
      this.here.numbers = [];
      this.here.paths = [];
    }
  };

  // Folders.

  #key(folder: string): string {
    return `${this.here.source} ${folder.toLowerCase()}`;
  }

  readonly #isOpen = (folder: string): boolean =>
    this.here.toggled[this.#key(folder)] ?? (this.#offered?.length ?? 0) <= few;

  toggle(folder: string): void {
    this.here.toggled[this.#key(folder)] = !this.#isOpen(folder);
  }

  // Playing.

  /** The one that a press of play is for: the first of those chosen. */
  get #next(): { path: string; number: number | null } | null {
    const [path] = this.here.paths;
    if (path !== undefined) return { path, number: null };
    const [sound] = this.sounds;
    return sound ? { path: sound.path, number: sound.number } : null;
  }

  /** Whether there is something to play or to stop. */
  get canPlay(): boolean {
    return this.player.path !== "" || this.#next !== null;
  }

  /** Whether what is chosen plays. */
  get plays(): boolean {
    const next = this.#next;
    return next !== null && this.player.path === next.path && this.#played === next.number;
  }

  /** Plays what is chosen, or stops it when it plays. */
  readonly play = async (): Promise<void> => {
    const next = this.#next;
    if (!next || this.plays) {
      this.player.stop();
      return;
    }
    this.#played = next.number;
    try {
      await this.#files.caughtUp({ path: next.path });
      const file = this.fileOf(next.path)?.path;
      await this.player.play(next.path, this.#tuning, file);
    } catch {
      this.#warn(t("sounds.cannotPlay", { path: next.path }));
    }
  };

  /** How what plays is to sound: a sound as its values say, and a file or music as it is. */
  get #tuning(): Tuning {
    const sound = this.all?.find(({ number }) => number === this.#played);
    return sound && !sound.music
      ? {
          volume: sound.volume / soundRules.mostVolume,
          pitch: sound.pitch,
          looping: sound.looping,
        }
      : { volume: 1, pitch: 1, looping: false };
  }

  /** Has what plays follow its values. For an `$effect`. */
  readonly follow = (): void => this.player.tune(this.#tuning);

  // Editing.

  #warn(text: string): void {
    this.#shell.say(text, { warn: true });
  }

  /** Waits for an edit until the page shows it, and says why the core refused it. True when it worked. */
  async #edit(edit: Promise<unknown>): Promise<boolean> {
    try {
      await edit;
      await this.#list.caughtUp({});
      return true;
    } catch (error) {
      this.#warn(errorText(error));
      return false;
    }
  }

  /** Makes a sound or music of each file chosen, and chooses the new ones. */
  readonly use = async (music: boolean): Promise<void> => {
    const { paths } = this;
    if (paths.length === 0 || !this.editable) return;
    const adding = messages.add({ paths, music });
    if (!(await this.#edit(adding))) return;
    const numbers = await adding;
    this.here.filter = "";
    this.#choose(numbers);
    this.here.last = numbers.at(-1) ?? null;
    if (numbers.length === 1) this.#visit(numbers[0] ?? 0);
  };

  // Files of the user's.

  /** Whether files can be brought into the map. */
  get canImport(): boolean {
    return this.#shell.importer !== null && this.#imported.get({})?.problem === null;
  }

  /** Whether one file is chosen, which another can take the place of. */
  get canReplace(): boolean {
    return this.canImport && this.paths.length === 1;
  }

  /** Imports sounds that the user chooses, and chooses them on the stage, to make sounds or music of. */
  readonly import = async (): Promise<void> => {
    const { here } = this;
    const added = (await this.#shell.importer?.bring(soundRules.extensions)) ?? [];
    await this.#imported.caughtUp({});
    const paths = added.map(slashed);
    const [first] = paths;
    // Another map may have been opened meanwhile.
    if (first === undefined || here !== this.here) return;
    sendTyped();
    here.source = "imported";
    here.fileFilter = "";
    here.numbers = [];
    here.paths = paths;
    here.last = first;
    for (const path of paths) this.#open(path);
    here.shows = first;
  };

  /**
   * Puts another file in the place of the one chosen. One of the game's is replaced in this map alone, for all that plays it. Any
   * kind will do: the game goes by what is in a file.
   */
  readonly replace = async (): Promise<void> => {
    const [path] = this.paths;
    if (path === undefined || !this.canReplace) return;
    await this.#files.caughtUp({ path });
    const place = this.fileOf(path)?.path ?? path;
    if (await this.#shell.importer?.replace(place, soundRules.extensions)) this.player.stop();
  };

  /** Sets values of the sounds chosen, as one edit. */
  readonly set = async (values: NewValues): Promise<void> => {
    await this.#edit(messages.set({ numbers: this.here.numbers, ...values }));
  };

  /** Gives the sounds chosen the game's own values. */
  readonly reset = async (): Promise<void> => {
    const numbers = this.sounds.filter(({ changed }) => changed).map(({ number }) => number);
    if (numbers.length > 0) await this.#edit(messages.reset({ numbers }));
  };

  /** Has the user type another name for the sound chosen, in the contents. */
  readonly startRename = (): void => {
    const [sound] = this.sounds;
    if (!sound || !this.editable) return;
    this.#shell.unfold("contents");
    if (!this.found.includes(sound)) this.here.filter = "";
    this.here.renaming = sound.number;
  };

  /** Gives a sound the name typed, or keeps the one it has when the user gave it up. */
  readonly renamed = async (number: number, name: string | null): Promise<void> => {
    this.here.renaming = null;
    if (name !== null) await this.rename(number, name);
  };

  /** Gives a sound another name, which the triggers follow. False when it was refused. */
  readonly rename = (number: number, name: string): Promise<boolean> =>
    this.#edit(messages.rename({ number, name: name.trim() }));

  /** Deletes the sounds chosen, and asks first when triggers use them. */
  readonly askDelete = async (): Promise<void> => {
    const { here, sounds } = this;
    if (sounds.length === 0 || !this.editable) return;
    try {
      const uses = await this.#shell.usedBy?.find(sounds.map(({ scriptName }) => scriptName));
      if (uses && uses.users.length > 0) here.deleting = { sounds, uses };
      else await this.delete(sounds);
    } catch (error) {
      this.#warn(errorText(error));
    }
  };

  readonly closeDialog = (): void => {
    this.here.deleting = null;
  };

  async delete(sounds: readonly SoundView[]): Promise<void> {
    this.closeDialog();
    if (this.#played !== null) this.player.stop();
    if (!(await this.#edit(messages.remove({ numbers: sounds.map(({ number }) => number) }))))
      return;
    const said =
      sounds.length === 1
        ? t("sounds.deletedOne", { name: sounds[0]?.name ?? "" })
        : t("sounds.deletedSeveral", { count: sounds.length });
    const key = this.keyOf("undo");
    this.#shell.say(key ? t("sounds.undoes", { said, key }) : said);
  }

  /** The menu of the sounds chosen. */
  menuOfSounds(): MenuItem[] {
    const { sounds, editable } = this;
    const [first] = sounds;
    const one = sounds.length === 1 ? first : undefined;
    return [
      {
        name: this.plays ? t("sounds.stop") : t("sounds.play"),
        note: this.keyOf("playSound"),
        run: this.play,
      },
      "line",
      {
        name: t("menu.rename"),
        note: this.keyOf("rename"),
        off: !one || !editable,
        run: this.startRename,
      },
      {
        name: t("sounds.copyScriptName"),
        off: !one,
        run: () => copyText(one?.scriptName ?? ""),
      },
      {
        name: t("command.replaceFile"),
        note: this.keyOf("replaceFile"),
        off: !this.canReplace,
        run: this.replace,
      },
      {
        name: t("sounds.reset"),
        off: !editable || !sounds.some(({ changed }) => changed),
        run: this.reset,
      },
      "line",
      {
        name: t("sounds.delete"),
        note: this.keyOf("deleteObject"),
        off: !editable,
        danger: true,
        run: this.askDelete,
      },
    ];
  }

  /** The menu of the files chosen. */
  menuOfFiles(): MenuItem[] {
    const off = !this.editable;
    return [
      {
        name: this.plays ? t("sounds.stop") : t("sounds.play"),
        note: this.keyOf("playSound"),
        run: this.play,
      },
      "line",
      {
        name: t("sounds.useAsSound"),
        note: this.keyOf("useAsSound"),
        off,
        run: () => this.use(false),
      },
      {
        name: t("sounds.useAsMusic"),
        note: this.keyOf("useAsMusic"),
        off,
        run: () => this.use(true),
      },
      "line",
      {
        name: t("command.replaceFile"),
        note: this.keyOf("replaceFile"),
        off: !this.canReplace,
        run: this.replace,
      },
    ];
  }
}
