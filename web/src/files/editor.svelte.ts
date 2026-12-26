import {
  type ChosenFile,
  errorText,
  type FileUse,
  FromMap,
  type ImportedFile,
  type ImportMode,
  type ImportUses,
  importRules,
  isRefusal,
  type LeftImport,
  part,
} from "../bridge/index.ts";
import {
  copyText,
  type Fact,
  type MenuItem,
  type Notice,
  type Shell,
  sendTyped,
  t,
  tCount,
} from "../controls/index.ts";
import { settings } from "../settings/index.ts";
import { dropped, type Found } from "./dropped.ts";
import {
  type Column,
  type FolderLine,
  fileOf,
  folderOf,
  foldersOf,
  inFolder,
  isIn,
  type Order,
  rowsOf,
  sizeOf,
  sizeText,
} from "./table.ts";

const messages = part("imports");

/** What the page asks the user, or has to say and leaves until it is read. */
export type Question =
  /** For a path, where the core has no window to ask in. */
  | {
      about: "path";
      title: string;
      action: string;
      hint: string;
      answer: (path: string | null) => void;
    }
  /** What to do with the files that the map has already. */
  | { about: "taken"; paths: string[]; answer: (replace: boolean | null) => void }
  /** Whether to take files out of the map, and what names them. */
  | { about: "remove"; files: ImportedFile[]; uses: FileUse[] }
  /** Which files something was not done with. */
  | { about: "left"; title: string; left: readonly LeftImport[] }
  /** What names files still by the paths they had. */
  | { about: "behind"; uses: readonly FileUse[] };

/** What changes of where files are; what is left out stays. */
export type Place = { folder?: string; mode?: ImportMode; teen?: boolean; locale?: string };

const defaultFolder = importRules.folder.replace(/\\$/, "");

/** The files of the map: which of them show, which are chosen, and what is done with them. */
export class FilesEditor {
  filter = $state("");
  kind = $state<ImportedFile["kind"] | null>(null);
  mode = $state<ImportMode | null>(null);
  locale = $state<string | null>(null);
  order = $state.raw<Order>({ by: "name", down: false });
  /** The file or the folder whose name is in a box to change. */
  renaming = $state.raw<{ file: string } | { folder: string } | null>(null);
  /** What is being brought into the map, for as long as it takes. */
  busy = $state("");
  filterBox = $state<HTMLInputElement>();

  readonly #shell: Shell;
  /** The folder that the user went to, which an undo can have taken away. */
  #place = $state("");
  readonly #list: FromMap<Record<string, never>, { files: ImportedFile[]; problem: string | null }>;
  readonly #uses: FromMap<{ paths: string[] }, ImportUses[]>;
  #closed = $state.raw<ReadonlySet<string>>(new Set());
  #question = $state.raw<{ map: string; of: Question } | null>(null);
  // The paths chosen, and the path of the map they are in: another map starts with none.
  #picked = $state.raw<{ map: string; paths: readonly string[] }>({ map: "", paths: [] });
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
  readonly chosen: ImportedFile[] = $derived.by(() =>
    this.rows.filter(({ path }) => this.#paths.has(path)),
  );

  constructor(shell: Shell) {
    this.#shell = shell;
    this.#list = new FromMap(shell, ["imports"], () => messages.list());
    const everyVersion = () =>
      Object.values(shell.map?.state.parts ?? {})
        .map(({ version }) => version)
        .join();
    this.#uses = new FromMap(shell, everyVersion, messages.uses);
  }

  get #map(): string {
    return this.#shell.map?.info.path ?? "";
  }

  /** What it asks or says; null for nothing. Another map has none. */
  get question(): Question | null {
    return this.#question?.map === this.#map ? this.#question.of : null;
  }

  #ask(of: Question): void {
    this.#question = { map: this.#map, of };
  }

  readonly closeQuestion = (): void => {
    const { question } = this;
    this.#question = null;
    if (question?.about === "taken" || question?.about === "path") question.answer(null);
  };

  #say(text: string, notice?: Notice): void {
    this.#shell.say(text, notice);
  }

  // What shows.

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
    const show = () => {
      this.chooseNone();
      this.#place = folder;
    };
    this.#shell.visit({
      key: folder.toLowerCase(),
      name: () => folder || t("imports.all"),
      note: "",
      show,
    });
    show();
  };

  // What is chosen.

  /** Whether a file is chosen. */
  isChosen({ path }: ImportedFile): boolean {
    return this.#paths.has(path);
  }

  /** The row picked last; -1 for none. */
  get at(): number {
    return this.#rowOf(this.#cursor);
  }

  #rowOf(path: string): number {
    return this.rows.findIndex((row) => row.path === path);
  }

  #choose(paths: readonly string[], last?: string): void {
    // What is typed is for what is chosen still.
    sendTyped();
    this.#picked = { map: this.#map, paths };
    if (last !== undefined) this.#last = this.#cursor = last;
  }

  /** Chooses a file: with Ctrl beside those chosen already, or no more, and with Shift all from the one picked last. */
  pick(file: ImportedFile, { ctrlKey = false, shiftKey = false } = {}): void {
    const { rows } = this;
    const { path } = file;
    const from = this.#rowOf(this.#last);
    if (shiftKey && from >= 0) {
      const to = this.#rowOf(path);
      const between = rows
        .slice(Math.min(from, to), Math.max(from, to) + 1)
        .map(({ path }) => path);
      const before = ctrlKey ? this.chosen.map(({ path }) => path) : [];
      this.#choose([...new Set([...before, ...between])]);
      this.#cursor = path;
    } else if (ctrlKey) {
      const paths = new Set(this.chosen.map(({ path }) => path));
      if (!paths.delete(path)) paths.add(path);
      this.#choose([...paths], path);
    } else {
      this.#choose([path], path);
    }
  }

  /** Picks the file some rows down from the one picked last, or up for less than 0. It gives its row; -1 when there is none. */
  step(by: number, shiftKey: boolean): number {
    const { at, rows } = this;
    const next = at < 0 ? 0 : Math.min(Math.max(at + by, 0), rows.length - 1);
    const file = rows[next];
    if (!file) return -1;
    this.pick(file, { shiftKey });
    return next;
  }

  readonly chooseAll = (): void => {
    this.#choose(this.rows.map(({ path }) => path));
  };

  readonly chooseNone = (): void => {
    this.#choose([]);
  };

  /** Chooses files that were just brought in or moved, and shows them where they are if the folder open does not have them. */
  async #goTo(paths: readonly string[]): Promise<void> {
    await this.#list.caughtUp({});
    const [first] = paths;
    const files = (this.files ?? []).filter(({ path }) => paths.includes(path));
    if (first === undefined || files.length === 0) return;
    if (!files.every(({ name }) => isIn(name, this.folder))) {
      const [folder = ""] = files.map(({ name }) => folderOf(name));
      this.openFolder(files.every(({ name }) => isIn(name, folder)) ? folder : "");
    }
    if (files.some((file) => !this.rows.includes(file))) this.clearFilters();
    this.#choose(paths, first);
  }

  // Bringing files in.

  /** The folder that files go to which are imported now. */
  get into(): string {
    return this.folder || defaultFolder;
  }

  readonly importFiles = async (): Promise<void> => this.#goTo(await this.#choosing(false));
  readonly importFolder = async (): Promise<void> => this.#goTo(await this.#choosing(true));

  /** Imports files of some kinds for another page, which does not show the folder open here. */
  readonly bringFor = async (extensions: readonly string[]): Promise<string[]> => [
    ...(await this.#choosing(false, defaultFolder, extensions)),
  ];

  /** Has the user choose what comes in, and gives the paths that it got. */
  #choosing(
    folder: boolean,
    into = this.into,
    extensions?: readonly string[],
  ): Promise<readonly string[]> {
    return this.#withPath(
      {
        title: folder ? t("imports.importFolder.title") : t("imports.importFiles.title"),
        action: t("imports.import"),
        hint: t("imports.pathHint"),
      },
      async (path) => {
        const found = await this.#look({ folder, into, extensions }, path);
        return this.#bring(
          found.map(({ path, source }) => ({ path, read: async () => ({ source }) })),
        );
      },
      [],
    );
  }

  /** What the user chooses on the computer, or what is at the path they typed; none when they gave up. */
  async #look(
    what: { folder: boolean; into: string; extensions?: readonly string[] | undefined },
    path: string | null,
  ): Promise<ChosenFile[]> {
    const { folder, into, extensions } = what;
    const found = await messages.choose({
      folder,
      into,
      paths: path === null ? null : [path],
      ...(extensions ? { extensions: [...extensions] } : {}),
    });
    if (found?.length === 0) {
      const kinds = extensions?.join(", ");
      this.#say(kinds ? t("imports.onlyKinds", { kinds }) : t("imports.nothingFound"), {
        warn: kinds !== undefined,
      });
    }
    return found ?? [];
  }

  /** Takes what was dropped on the page into a folder. */
  async drop(data: DataTransfer, folder = this.into): Promise<void> {
    try {
      const found = await dropped(data, folder);
      if (found.length === 0) this.#say(t("imports.nothingFound"));
      await this.#goTo(await this.#bring(found));
    } catch (error) {
      this.#say(errorText(error), { warn: true });
    }
  }

  /** Imports files, and gives the paths of those that the map has now. */
  async #bring(found: readonly Found[]): Promise<readonly string[]> {
    if (found.length === 0) return [];
    await this.#list.caughtUp({});
    const there = new Set(this.files?.map(({ path }) => path.toLowerCase()));
    const isThere = ({ path }: Found) => there.has(path.toLowerCase());
    const taken = found.filter(isThere).map(({ path }) => path);
    const replace = taken.length > 0 ? await this.#askTaken(taken) : false;
    if (replace === null) return [];
    const wanted = replace ? found : found.filter((file) => !isThere(file));
    if (wanted.length === 0) return [];
    const left: LeftImport[] = [];
    let added: readonly string[] = [];
    try {
      const files = [];
      for (const [at, { path, read }] of wanted.entries()) {
        this.busy = t("imports.reading", { at: at + 1, count: wanted.length });
        try {
          files.push({ path, ...(await read()) });
        } catch (error) {
          if (isRefusal(error, "noMap")) throw error;
          left.push({ path, taken: false, reason: errorText(error) });
        }
      }
      this.busy = tCount("imports.importing", files.length);
      const done = await messages.add({ files, replace });
      left.push(...done.left);
      added = done.added;
      if (added.length > 0) this.#say(tCount("imports.imported", added.length));
    } catch (error) {
      this.#say(errorText(error), { warn: true });
    } finally {
      this.busy = "";
    }
    if (left.length > 0) this.#ask({ about: "left", title: t("imports.left.notImported"), left });
    return added;
  }

  #askTaken(paths: string[]): Promise<boolean | null> {
    return this.#answered((answer) => ({ about: "taken", paths, answer }));
  }

  /** Asks something, and gives the answer; null when the user gave up. */
  #answered<Answer>(
    question: (answer: (answer: Answer | null) => void) => Question,
  ): Promise<Answer | null> {
    return new Promise((resolve) => {
      this.#ask(
        question((answer) => {
          this.#question = null;
          resolve(answer);
        }),
      );
    });
  }

  /** Puts another file's content in the place of the one chosen. */
  readonly replace = async (): Promise<void> => {
    const [file] = this.chosen;
    if (file) await this.#replace(file.path);
  };

  /** Puts a file in the place of one for another page, which knows what kinds can stand there. */
  readonly replaceFor = (path: string, extensions: readonly string[]): Promise<boolean> =>
    this.#replace(path.replaceAll("/", "\\"), extensions);

  #replace(path: string, extensions?: readonly string[]): Promise<boolean> {
    return this.#withPath(
      {
        title: t("imports.replace.title", { name: fileOf(path) }),
        action: t("imports.replace"),
        hint: "",
      },
      async (typed) => {
        const [chosen] = await this.#look({ folder: false, into: "", extensions }, typed);
        if (!chosen) return false;
        const [now, other] = [path, chosen.path].map((each) => /\.[^.\\]*$/.exec(each)?.[0] ?? "");
        if (!extensions && now?.toLowerCase() !== other?.toLowerCase()) {
          this.#say(t("imports.otherType", { now: now ?? "", other: other ?? "" }), { warn: true });
          return false;
        }
        const { source } = chosen;
        const { left } = await messages.add({ files: [{ path, source }], replace: true });
        const [refused] = left;
        if (refused) this.#say(refused.reason, { warn: true });
        else this.#say(t("imports.replaced", { name: fileOf(path) }));
        return !refused;
      },
      false,
    );
  }

  // Taking files out, and away.

  readonly export = (): Promise<void> => this.#export(this.chosen);

  exportFolder(folder: string): Promise<void> {
    return this.#export(this.#in(folder));
  }

  #export(files: readonly ImportedFile[]): Promise<void> {
    const paths = files.map(({ path }) => path);
    const [first] = paths;
    if (first === undefined) return Promise.resolve();
    const one = paths.length === 1;
    return this.#withPath(
      {
        title: one
          ? t("imports.export.title", { name: fileOf(first) })
          : t("imports.export.several"),
        action: t("imports.export"),
        hint: one ? t("imports.export.fileHint") : t("imports.export.folderHint"),
      },
      async (to) => {
        const target = one ? { file: to } : { folder: to };
        const done = await messages.export({ paths, ...target });
        if (!done) return;
        const count = paths.length - done.left.length;
        if (count > 0) this.#say(tCount("imports.exported", count, { path: done.path }));
        if (done.left.length === 0) return;
        this.#ask({ about: "left", title: t("imports.left.notExported"), left: done.left });
      },
      undefined,
    );
  }

  readonly askRemove = (): Promise<void> => this.#askRemove(this.chosen);

  removeFolder(folder: string): Promise<void> {
    return this.#askRemove(this.#in(folder));
  }

  /** Asks whether to take files out of the map, with what names them, unless the settings have it ask nothing. */
  async #askRemove(files: ImportedFile[]): Promise<void> {
    if (files.length === 0) return;
    if (!settings.confirm) return this.remove(files);
    try {
      const uses = await messages.uses({ paths: files.map(({ path }) => path) });
      this.#ask({ about: "remove", files, uses: onceEach(uses.flatMap((each) => each.uses)) });
    } catch (error) {
      this.#say(errorText(error), { warn: true });
    }
  }

  readonly remove = async (files: readonly ImportedFile[]): Promise<void> => {
    this.#question = null;
    const { rows, at } = this;
    try {
      await messages.remove({ paths: files.map(({ path }) => path) });
      const key = this.#shell.keyOf("undo");
      this.#say(
        key
          ? tCount("imports.removed", files.length, { key })
          : tCount("imports.removedOnly", files.length),
      );
      // The next one down has its place, so that Delete can be pressed again.
      const gone = new Set(files.map(({ path }) => path));
      const next = rows.slice(Math.max(at, 0)).find(({ path }) => !gone.has(path));
      this.#choose(next ? [next.path] : [], next?.path ?? "");
    } catch (error) {
      this.#say(errorText(error), { warn: true });
    }
  };

  // Moving.

  /** Gives the file chosen another path, as object data name it. False when it was refused. */
  setName(file: ImportedFile, name: string): Promise<boolean> {
    return this.#move([{ path: file.path, name: name.trim() }]);
  }

  /** Changes where the files chosen are. They keep their own names. */
  setPlace(files: readonly ImportedFile[], { folder, ...place }: Place): Promise<boolean> {
    return this.#move(
      files.map(({ path, name }) => ({
        path,
        ...place,
        ...(folder === undefined ? {} : { name: inFolder(plainFolder(folder), fileOf(name)) }),
      })),
    );
  }

  /** Puts the files chosen in a folder, where one was dragged to. The folder that shows stays. */
  async moveInto(folder: string): Promise<void> {
    const files = this.chosen.filter(({ name }) => folderOf(name) !== folder);
    if (files.length === 0) return;
    const moved = files.map(({ path, name }) => ({ path, name: inFolder(folder, fileOf(name)) }));
    if (await this.#move(moved, false))
      this.#say(tCount("imports.moved", files.length, { folder }));
  }

  /** Gives the file or the folder that is renamed the name typed; null when the user gave it up. */
  async renamed(name: string | null): Promise<void> {
    const { renaming } = this;
    this.renaming = null;
    const typed = name?.trim();
    if (!renaming || !typed) return;
    if ("folder" in renaming) {
      const { folder } = renaming;
      const now = inFolder(folderOf(folder), plainFolder(typed));
      const files = this.#in(folder);
      const moved = files.map(({ path, name }) => ({
        path,
        name: now + name.slice(folder.length),
      }));
      const shown = isIn(`${this.folder}\\`, folder)
        ? now + this.folder.slice(folder.length)
        : null;
      if ((await this.#move(moved, false)) && shown !== null) this.#place = shown;
      return;
    }
    const file = this.files?.find(({ path }) => path === renaming.file);
    if (file) await this.setName(file, inFolder(folderOf(file.name), typed));
  }

  readonly rename = (): void => {
    const [file] = this.chosen;
    if (file && this.chosen.length === 1) this.renaming = { file: file.path };
  };

  async #move(
    files: Parameters<typeof messages.move>[0]["files"],
    follow = true,
  ): Promise<boolean> {
    try {
      const { paths, behind } = await messages.move({ files });
      // They are chosen by the old paths until the list has the new ones.
      const before = this.chosen.map(({ path }) => path);
      if (before.length > 0) this.#picked = { map: this.#map, paths: [...before, ...paths] };
      if (follow) await this.#goTo(paths);
      if (behind.length > 0) this.#ask({ about: "behind", uses: onceEach(behind) });
      return true;
    } catch (error) {
      this.#say(errorText(error), { warn: true });
      return false;
    }
  }

  // What is known of a file.

  /** What names a file: null until that is found, or with why it was not. */
  usesOf({ path }: ImportedFile): { found: ImportUses | null; problem: string } {
    const args = { paths: [path] };
    return { found: this.#uses.get(args)?.[0] ?? null, problem: this.#uses.problem(args) };
  }

  /** Goes to what names a file, where a page shows that; null when none does. */
  wayTo({ user, kind, id }: FileUse): (() => void) | null {
    const { showObject } = this.#shell;
    if (user === "object" && kind && id && showObject) return () => showObject(kind, id);
    if (["trigger", "variable", "script"].includes(user))
      return () => this.#shell.show("showTriggers");
    return user === "light" ? () => this.#shell.show("showTerrain") : null;
  }

  readonly facts = (): Fact[] => {
    const { files } = this;
    if (!files || files.length === 0) return [];
    const value = tCount("imports.count", files.length, { size: sizeText(sizeOf(files)) });
    return [{ name: t("imports.fact"), value }];
  };

  /** Copies the paths of the files chosen, as object data name them. */
  readonly copy = async (): Promise<void> => {
    const names = this.chosen.map(({ name }) => name);
    if (names.length === 0) return;
    if (await copyText(names.join("\n"))) this.#say(tCount("imports.copied", names.length));
    else this.#say(t("notice.notCopied"), { warn: true });
  };

  /** What the menu of the files chosen offers. */
  menu(): MenuItem[] {
    const one = this.chosen.length === 1;
    const keyOf = (command: string) => this.#shell.keyOf(command);
    const off = this.problem !== "";
    return [
      { name: t("imports.copyPath"), note: keyOf("copy"), run: this.copy },
      { name: t("imports.exportMore"), note: keyOf("exportFiles"), run: this.export },
      "line",
      { name: t("menu.rename"), note: keyOf("rename"), off: !one || off, run: this.rename },
      {
        name: t("imports.replaceMore"),
        note: keyOf("replaceFile"),
        off: !one || off,
        run: this.replace,
      },
      "line",
      {
        name: t("imports.remove"),
        note: keyOf("deleteObject"),
        danger: true,
        off,
        run: this.askRemove,
      },
    ];
  }

  /** What the menu of a folder offers. */
  folderMenu(folder: string): MenuItem[] {
    const off = this.problem !== "";
    const rename = () => {
      this.renaming = { folder };
    };
    return [
      {
        name: t("imports.importFilesMore"),
        note: this.#shell.keyOf("importFiles"),
        off,
        run: this.importFiles,
      },
      {
        name: t("imports.importFolderMore"),
        note: this.#shell.keyOf("importFolder"),
        off,
        run: this.importFolder,
      },
      "line",
      { name: t("imports.exportMore"), run: () => this.exportFolder(folder) },
      { name: t("menu.rename"), off: folder === "" || off, run: rename },
      "line",
      { name: t("imports.remove"), danger: true, off, run: () => this.removeFolder(folder) },
    ];
  }

  #in(folder: string): ImportedFile[] {
    return (this.files ?? []).filter(({ name }) => isIn(name, folder));
  }

  /**
   * Does something with a path that the core asks for (null), or the page where the core has no window. It gives `none` when that
   * did not work, or the user gave up.
   */
  async #withPath<Result>(
    question: Omit<Extract<Question, { about: "path" }>, "about" | "answer">,
    go: (path: string | null) => Promise<Result>,
    none: Result,
  ): Promise<Result> {
    try {
      try {
        return await go(null);
      } catch (error) {
        if (!isRefusal(error, "noDialogs")) throw error;
      }
      const path = await this.#answered<string>((answer) => ({
        about: "path",
        ...question,
        answer,
      }));
      return path === null ? none : await go(path);
    } catch (error) {
      this.#say(errorText(error), { warn: true });
      return none;
    }
  }
}

/** A folder as it is typed, without the slashes around it. */
const plainFolder = (folder: string): string =>
  folder
    .trim()
    .replaceAll("/", "\\")
    .replace(/^\\+|\\+$/g, "");

/** Each place once: several files can be named by the same one. */
export function onceEach(uses: readonly FileUse[]): FileUse[] {
  const seen = new Map(
    uses.map((use) => [[use.user, use.kind, use.id, use.name, use.field].join("|"), use]),
  );
  return [...seen.values()];
}
