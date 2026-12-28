import { FromMap, type ImportedFile, type ImportMode, part } from "../bridge/index.ts";
import {
  clicked,
  type Held,
  isTyping,
  type Place,
  type Shell,
  sendTyped,
  t,
} from "../controls/index.ts";
import {
  type Column,
  type FolderLine,
  folderOf,
  foldersOf,
  isIn,
  type Order,
  rowsOf,
} from "./table.ts";

const messages = part("imports");

/** The files of the map: which of them show, in what order, and which are chosen. */
export class FilesTable {
  filter = $state("");
  kind = $state<ImportedFile["kind"] | null>(null);
  mode = $state<ImportMode | null>(null);
  locale = $state<string | null>(null);
  order = $state.raw<Order>({ by: "name", down: false });
  filterBox = $state<HTMLInputElement>();

  readonly #shell: Shell;
  /** The folder that the user went to, which an undo can have taken away. */
  #place = $state("");
  readonly #list: FromMap<Record<string, never>, { files: ImportedFile[]; problem: string | null }>;
  #closed = $state.raw<ReadonlySet<string>>(new Set());
  // The paths chosen, and the number of the map they are in: another map starts with none. While files are moved, they are the old
  // paths and the new ones.
  #picked = $state.raw<{ map: number; paths: readonly string[]; moving?: boolean }>({
    map: 0,
    paths: [],
  });
  /** How often other files were chosen. Those that only got other paths are the same ones still. */
  choices = $state(0);
  /** The one picked last without Shift, which Shift goes on from. */
  #last = $state("");
  /** The one picked last, which the arrows go on from. */
  #cursor = $state("");

  /** The files of the map, by their paths; null until they are there. */
  readonly files: ImportedFile[] | null = $derived.by(() => this.#list.get({})?.files ?? null);
  /** Why they cannot be edited, or not be shown; "" when they can. */
  readonly problem: string = $derived.by(
    () => this.#list.get({})?.problem ?? this.#list.problem({}),
  );
  /** The folder whose files show, with all in it; "" for every file. It is the next one around the user's while that is gone. */
  readonly folder: string = $derived.by(() => {
    const { files } = this;
    let folder = this.#place;
    while (files && folder && !files.some(({ name }) => isIn(name, folder))) {
      folder = folderOf(folder);
    }
    return folder;
  });
  readonly folders: FolderLine[] = $derived.by(() =>
    foldersOf(this.files ?? [], (key) => this.#closed.has(key)),
  );
  /** The files that show, in their order. */
  readonly rows: ImportedFile[] = $derived.by(() => {
    const { folder, filter, kind, mode, locale } = this;
    return rowsOf(this.files ?? [], { folder, filter, kind, mode, locale }, this.order);
  });
  readonly #paths: ReadonlySet<string> = $derived.by(
    () => new Set(this.#picked.map === this.#map ? this.#picked.paths : []),
  );
  /** The files chosen, among those that show: nothing is done with one that the user does not see. */
  readonly chosen: ImportedFile[] = $derived.by(() => {
    // One that was moved shows a moment after the list has it.
    const files = this.#picked.moving ? (this.files ?? []) : this.rows;
    return files.filter(({ path }) => this.#paths.has(path));
  });

  constructor(shell: Shell) {
    this.#shell = shell;
    this.#list = new FromMap(shell, ["imports"], () => messages.list());
  }

  get #map(): number {
    return this.#shell.map?.id ?? 0;
  }

  /** Waits until the page has the files as the map has them now. */
  caughtUp(): Promise<unknown> {
    return this.#list.caughtUp({});
  }

  /** All the files in a folder. */
  allIn(folder: string): ImportedFile[] {
    return (this.files ?? []).filter(({ name }) => isIn(name, folder));
  }

  /**
   * Asks for the files again while they cannot be edited: another program may only have had the list for a moment. The core then
   * says that they are others.
   */
  readonly lookAgain = (): void => {
    if (this.problem) messages.list().catch(() => {});
  };

  // What shows.

  /** Where the user is: another text once they have chosen, opened or filtered anything else. */
  get moment(): string {
    const { choices, filter, kind, mode, locale } = this;
    return JSON.stringify([this.#map, choices, this.#place, filter, kind, mode, locale]);
  }

  get narrowed(): boolean {
    return this.filter !== "" || this.kind !== null || this.mode !== null || this.locale !== null;
  }

  readonly clearFilters = (): void => {
    this.filter = "";
    this.kind = this.mode = this.locale = null;
  };

  readonly focusFilter = (): void => {
    this.filterBox?.focus();
    this.filterBox?.select();
  };

  sortBy(by: Column): void {
    this.order = { by, down: this.order.by === by && !this.order.down };
  }

  toggle({ key }: Pick<FolderLine, "key">): void {
    const closed = new Set(this.#closed);
    if (!closed.delete(key)) closed.add(key);
    this.#closed = closed;
  }

  /** Shows the files of a folder, to which back goes from the next one. */
  readonly openFolder = (folder: string): void => {
    this.#shell.visit(this.#placeOf(folder));
    this.#show(folder);
  };

  /** The folder that shows, as a place to go back to. */
  readonly placeNow = (): Place => this.#placeOf(this.#place);

  #placeOf(folder: string): Place {
    return {
      key: folder.toLowerCase(),
      name: () => folder || t("imports.all"),
      note: "",
      show: () => this.#show(folder),
    };
  }

  #show(folder: string): void {
    this.chooseNone();
    this.#place = folder;
  }

  /** Goes on showing the folder that the user went to, where it or one around it has another path now. */
  followFolder(before: string, now: string): void {
    if (isIn(`${this.#place}\\`, before)) this.#place = now + this.#place.slice(before.length);
  }

  /** Shows files where they are if the folder open does not have them, and what is typed anywhere stays as it is. */
  #reveal(files: readonly ImportedFile[]): void {
    if (!files.every(({ name }) => isIn(name, this.folder))) {
      const [first = ""] = files.map(({ name }) => folderOf(name));
      const folder = files.every(({ name }) => isIn(name, first)) ? first : "";
      // A place of another page's would not lead here.
      if (this.#shell.shows("showFiles")) this.#shell.visit(this.#placeOf(folder));
      this.#place = folder;
    }
    if (files.some((file) => !this.rows.includes(file))) this.clearFilters();
  }

  #filesAt(paths: readonly string[]): ImportedFile[] {
    return (this.files ?? []).filter(({ path }) => paths.includes(path));
  }

  // What is chosen.

  /** Whether a file is chosen. */
  readonly isChosen = ({ path }: ImportedFile): boolean => this.#paths.has(path);

  /** The row picked last; -1 for none. */
  get at(): number {
    return this.rows.findIndex(({ path }) => path === this.#cursor);
  }

  /** Chooses files by their paths, as the user does. Shift and the arrows go on from the last one given. */
  choose(paths: readonly string[], last?: string): void {
    // What is typed is for what is chosen still.
    sendTyped();
    this.#choose(paths, last);
  }

  #choose(paths: readonly string[], last?: string): void {
    const { chosen } = this;
    if (paths.length !== chosen.length || !chosen.every(({ path }) => paths.includes(path))) {
      this.choices++;
    }
    this.#picked = { map: this.#map, paths };
    if (last !== undefined) this.#last = this.#cursor = last;
  }

  /**
   * Has the files chosen stay so where some got other paths, by the new path of each old one: by the old ones too, until the list has
   * the new ones. Ends once it has them.
   * @param since The `moment` at which the user moved the files, to show them where they are now, unless the user has gone on by then.
   * Null to leave what shows.
   */
  async followChosen(moved: ReadonlyMap<string, string>, since: string | null): Promise<void> {
    const now = (path: string) => moved.get(path) ?? path;
    const map = this.#map;
    const before = this.chosen.map(({ path }) => path);
    const after = before.map(now);
    const both = { map, paths: [...before, ...after], moving: true };
    if (before.length > 0) this.#picked = both;
    await this.caughtUp();
    if (map !== this.#map) return;
    // Others may have been chosen meanwhile.
    if (this.#picked === both) {
      this.#picked = { map, paths: after };
    } else if (!this.#picked.moving) {
      // They may have been chosen by the paths that the list had still.
      this.#picked = { map, paths: this.#picked.paths.map(now) };
    }
    this.#last = now(this.#last);
    this.#cursor = now(this.#cursor);
    if (since === this.moment) this.#reveal(this.#filesAt([...moved.values()]));
  }

  /** Chooses a file: with Ctrl beside those chosen already, or no more, and with Shift all from the one picked last. */
  pick({ path }: ImportedFile, held: Held = {}): void {
    const rows = this.rows.map((row) => row.path);
    const chosen = this.chosen.map((file) => file.path);
    const paths = clicked(rows, chosen, this.#last, path, held);
    if (held.shiftKey && rows.includes(this.#last)) {
      this.choose(held.ctrlKey ? [...new Set([...chosen, ...paths])] : paths);
      this.#cursor = path;
    } else {
      this.choose(paths, path);
    }
  }

  /** Picks the file some rows down from the one picked last, or up for less than 0. It gives its row; -1 when there is none. */
  step(by: number, shiftKey: boolean): number {
    const { at, rows } = this;
    const next = Math.min(Math.max(at + by, 0), rows.length - 1);
    const file = rows[next];
    if (!file) return -1;
    this.pick(file, { shiftKey });
    return next;
  }

  readonly chooseAll = (): void => {
    this.choose(this.rows.map(({ path }) => path));
  };

  readonly chooseNone = (): void => {
    this.choose([]);
  };

  /**
   * Chooses files that were just brought in, and shows them where they are. The user may have gone on meanwhile, or be typing: then
   * all stays as it is.
   * @param since The `moment` at which they had the files brought in.
   */
  async goTo(paths: readonly string[], since: string): Promise<void> {
    await this.caughtUp();
    const [first] = paths;
    const files = this.#filesAt(paths);
    if (first === undefined || files.length === 0 || since !== this.moment || isTyping()) return;
    this.#reveal(files);
    this.#choose(paths, first);
  }

  /** Chooses the file that comes to the place of some that were taken out, or none, unless the user has gone on since a `moment`. */
  goOnTo(file: ImportedFile | undefined, since: string): void {
    if (since === this.moment) this.#choose(file ? [file.path] : [], file?.path ?? "");
  }
}
