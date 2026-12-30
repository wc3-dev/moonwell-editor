import {
  FromMap,
  type GameSound,
  type ImportsView,
  part,
  type SoundFileView,
  type SoundView,
} from "../bridge/index.ts";
import { clicked, type Held, isTyping, type Shell, sendTyped } from "../controls/index.ts";
import type { SoundEditor } from "./editor.svelte.ts";
import { foldersOf, isFound, plainOf, type Row, rowsOf } from "./files.ts";
import type { Here, Source } from "./here.svelte.ts";

const messages = part("sounds");
const imports = part("imports");

// With no more files than this every folder is open at first.
const few = 200;

/** A path as the sounds have it, where the map's files have backslashes. */
const slashed = (path: string): string => path.replaceAll("\\", "/");

/** The files of the stage, which can become a sound: the game's, and those that the user brought into the map. */
export class SoundFiles {
  readonly #editor: Pick<SoundEditor, "here">;
  readonly #game: FromMap<object, GameSound[]>;
  readonly #imported: FromMap<object, ImportsView>;
  readonly #files: FromMap<{ path: string }, SoundFileView>;

  /** The files that the stage can show; null until they are there. */
  readonly #offered: GameSound[] | null = $derived.by(() => {
    const { source } = this.#editor.here;
    if (source !== "imported") {
      const game = this.#game.get({});
      return game?.filter(({ music }) => music === (source === "music")) ?? null;
    }
    const files = this.#imported.get({})?.files;
    if (!files) return null;
    // The map names a file for one graphics mode or language by its name alone, which several can share.
    const names = new Map(
      files
        .filter(({ kind, size }) => kind === "sound" && size !== null)
        .map(({ name }) => [name.toLowerCase(), slashed(name)]),
    );
    return [...names.values()].map((path) => ({ path, label: "", music: false }));
  });
  readonly #paths: ReadonlySet<string> | null = $derived.by(
    () => this.#offered && new Set(this.#offered.map(({ path }) => path)),
  );

  /** The files chosen, but for those that an undo or another page has taken away or given another name. */
  readonly chosen: string[] = $derived.by(() =>
    this.#editor.here.paths.filter((path) => this.#paths?.has(path) ?? true),
  );

  /** The rows of the stage; null until they are there. */
  readonly rows: Row[] | null = $derived.by(() => {
    const offered = this.#offered;
    const filter = this.#editor.here.fileFilter.trim();
    if (!offered) return null;
    if (!filter) return rowsOf(offered, this.#isOpen);
    return rowsOf(
      offered.filter((file) => isFound(file, filter)),
      () => true,
    );
  });

  constructor(shell: Shell, editor: Pick<SoundEditor, "here">) {
    this.#editor = editor;
    this.#game = new FromMap(shell, [], () => messages.game());
    this.#imported = new FromMap(shell, ["imports"], () => imports.list());
    this.#files = new FromMap(shell, ["imports"], messages.file);
  }

  /** Why the files of the stage cannot be shown; "" when they can. */
  get problem(): string {
    const { source } = this.#editor.here;
    return source === "imported" ? this.#imported.problem({}) : this.#game.problem({});
  }

  /** Whether the files of the map can be changed. */
  get canImport(): boolean {
    return this.#imported.get({})?.problem === null;
  }

  /** What a file is; null until it is known. */
  of(path: string): SoundFileView | null {
    return this.#files.get({ path });
  }

  /** What a file is as the map has it now. */
  async now(path: string): Promise<SoundFileView | null> {
    await this.#files.caughtUp({ path });
    return this.of(path);
  }

  /** The game's own file of a path; undefined when it has none. */
  ofGame(path: string): GameSound | undefined {
    const plain = plainOf(path);
    return this.#game.get({})?.find((file) => plainOf(file.path) === plain);
  }

  /** Shows other files on the stage. */
  readonly showSource = (source: Source): void => {
    const { here } = this.#editor;
    here.source = source;
    here.paths = [];
  };

  /** Chooses a file on the stage, or with a key held several. */
  readonly pick = (path: string, held?: Held): void => {
    sendTyped();
    const { here } = this.#editor;
    const list = (this.rows ?? []).flatMap((row) => (row.folder ? [] : [row.path]));
    const last = typeof here.last === "string" ? here.last : null;
    here.paths = clicked(list, this.chosen, last, path, held);
    here.numbers = [];
    if (!held?.shiftKey || last === null || !list.includes(last)) here.last = path;
  };

  /** Has the stage show the file of a sound, when the game or the map has it, also when the filter does not find that. */
  reveal({ path, imported }: SoundView): void {
    const own = { path: slashed(path), label: "", music: false };
    const file = imported ? own : this.ofGame(path);
    if (!file) return;
    const { here } = this.#editor;
    here.source = imported ? "imported" : file.music ? "music" : "sounds";
    if (!isFound(file, here.fileFilter.trim())) here.fileFilter = "";
    this.#open(file.path);
  }

  /**
   * Chooses files on the stage that were just brought into the map, once it has them. The user may have gone on meanwhile, or be
   * typing: then all stays as it is.
   * @param here What the page kept of that map.
   * @param since The `moment` of it at which they had the files brought in.
   */
  async choose(paths: readonly string[], here: Here, since: string): Promise<void> {
    await this.#imported.caughtUp({});
    const files = this.#imported.get({})?.files ?? [];
    const added = [
      ...new Set(files.filter(({ path }) => paths.includes(path)).map(({ name }) => slashed(name))),
    ];
    const [first] = added;
    // Another map may have been opened meanwhile.
    if (first === undefined || here !== this.#editor.here || since !== here.moment || isTyping())
      return;
    here.source = "imported";
    here.fileFilter = "";
    here.numbers = [];
    here.paths = added;
    here.last = first;
    for (const path of added) this.#open(path);
    here.shows = first;
  }

  /** Opens the folders around a file, and has the stage show it. */
  #open(path: string): void {
    const { here } = this.#editor;
    for (const folder of foldersOf(path)) here.toggled[this.#key(folder)] = true;
    here.shows = path;
  }

  #key(folder: string): string {
    return `${this.#editor.here.source} ${folder.toLowerCase()}`;
  }

  readonly #isOpen = (folder: string): boolean =>
    this.#editor.here.toggled[this.#key(folder)] ?? (this.#offered?.length ?? 0) <= few;

  /** Opens or closes a folder. */
  toggle(folder: string): void {
    this.#editor.here.toggled[this.#key(folder)] = !this.#isOpen(folder);
  }
}
