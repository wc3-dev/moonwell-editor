import {
  type FileUse,
  type FileUser,
  FromMap,
  type ImportedFile,
  type ImportUses,
  inSystemDialog,
  part,
} from "../bridge/index.ts";
import {
  copyText,
  type Fact,
  type Shell,
  sayWhy,
  sizeText,
  t,
  tCount,
  tried,
} from "../controls/index.ts";
import { settings } from "../settings/index.ts";
import { Folding } from "../values/index.ts";
import { FilesTable } from "./filesTable.svelte.ts";
import { Importing } from "./importing.svelte.ts";
import { Moving } from "./moving.svelte.ts";
import { Questions } from "./questions.svelte.ts";
import { fileOf, sizeOf } from "./table.ts";
import { onceEach } from "./uses.ts";

const messages = part("imports");

/** The pages that show what names a file, where there is no way to the very thing. */
const pages: { [user in FileUser]?: string } = {
  trigger: "showTriggers",
  variable: "showTriggers",
  script: "showTriggers",
  sound: "showSounds",
  light: "showTerrain",
};

/** The files of the map: the table that shows them, what is asked about them, and what is done with them. */
export class FilesEditor {
  readonly table: FilesTable;
  readonly questions: Questions;
  readonly importing: Importing;
  readonly moving: Moving;
  /** Which sections of the inspector are open. */
  readonly folding = new Folding();
  readonly #shell: Shell;
  readonly #uses: FromMap<{ paths: string[] }, ImportUses[]>;

  constructor(shell: Shell) {
    this.#shell = shell;
    this.table = new FilesTable(shell);
    this.questions = new Questions(shell);
    this.moving = new Moving(shell, this.table, this.questions);
    this.importing = new Importing(shell, this.table, this.questions, this.moving);
    const everyVersion = () =>
      Object.values(shell.map?.state.parts ?? {})
        .map(({ version }) => version)
        .join();
    this.#uses = new FromMap(shell, everyVersion, messages.uses);
  }

  /** The first key of a command, as a menu shows it. */
  keyOf(command: string): string {
    return this.#shell.keyOf(command);
  }

  // Taking files out, and away.

  readonly export = (): Promise<void> => this.#export(this.table.chosen);

  exportFolder(folder: string): Promise<void> {
    return this.#export(this.table.allIn(folder));
  }

  #export(files: readonly ImportedFile[]): Promise<void> {
    const paths = files.map(({ path }) => path);
    const [first] = paths;
    if (first === undefined) return Promise.resolve();
    const one = paths.length === 1;
    return this.questions.withPath(
      {
        title: one
          ? t("imports.export.title", { name: fileOf(first) })
          : t("imports.export.several"),
        action: t("imports.export"),
        hint: one ? t("imports.export.fileHint") : t("imports.export.folderHint"),
      },
      async (to) => {
        const target = one ? { file: to } : { folder: to };
        const exports = () => messages.export({ paths, ...target });
        const done = await (to === null ? inSystemDialog(exports) : exports());
        if (!done) return;
        const { left, path } = done;
        const count = paths.length - left.length;
        if (count > 0) this.#shell.say(tCount("imports.exported", count, { path }));
        if (left.length === 0) return;
        this.questions.ask({ about: "left", title: t("imports.left.notExported"), left });
      },
      undefined,
    );
  }

  readonly askRemove = (): Promise<void> => this.#askRemove(this.table.chosen);

  removeFolder(folder: string): Promise<void> {
    return this.#askRemove(this.table.allIn(folder));
  }

  /** Asks whether to take files out of the map, with what names them, unless the settings have it ask nothing. */
  async #askRemove(files: ImportedFile[]): Promise<void> {
    if (files.length === 0) return;
    if (!settings.confirm) return this.remove(files);
    try {
      const found = await messages.uses({ paths: files.map(({ path }) => path) });
      const uses = onceEach(
        found.filter((each) => !this.#isThereWithout(each, files)).flatMap((each) => each.uses),
      );
      const findsAnother = uses.length === 0 && found.some((each) => each.uses.length > 0);
      this.questions.ask({ about: "remove", files, uses, findsAnother });
    } catch (error) {
      sayWhy(this.#shell, error);
    }
  }

  /** Whether what names a file finds one still without some: the game's, or the map's for another mode or language. */
  #isThereWithout({ path, ofGame }: ImportUses, gone: readonly ImportedFile[]): boolean {
    const paths = new Set(gone.map((file) => file.path));
    const all = this.table.files ?? [];
    const name = all.find((file) => file.path === path)?.name.toLowerCase();
    return ofGame || all.some((file) => !paths.has(file.path) && file.name.toLowerCase() === name);
  }

  readonly remove = async (files: readonly ImportedFile[]): Promise<void> => {
    const { rows, at, moment } = this.table;
    const paths = files.map(({ path }) => path);
    if (!(await tried(this.#shell, () => messages.remove({ paths })))) return;
    const key = this.#shell.keyOf("undo");
    this.#shell.say(
      key
        ? tCount("imports.removed", files.length, { key })
        : tCount("imports.removedOnly", files.length),
    );
    // The next one down has its place, so that Delete can be pressed again.
    const next = rows.slice(Math.max(at, 0)).find(({ path }) => !paths.includes(path));
    this.table.goOnTo(next, moment);
  };

  /** Copies the paths of the files chosen, as object data name them. */
  readonly copy = async (): Promise<void> => {
    const names = this.table.chosen.map(({ name }) => name);
    if (names.length === 0) return;
    if (await copyText(names.join("\n"))) this.#shell.say(tCount("imports.copied", names.length));
    else this.#shell.say(t("notice.notCopied"), { warn: true });
  };

  // What is known of a file.

  /** What names a file: null until that is found, or with why it was not. */
  usesOf({ path }: ImportedFile): { found: ImportUses | null; problem: string } {
    const args = { paths: [path] };
    return { found: this.#uses.get(args)?.[0] ?? null, problem: this.#uses.problem(args) };
  }

  /** Goes to what names a file, where a page shows that; null when none does. */
  wayTo({ user, kind, id }: FileUse): (() => void) | null {
    const { showObject, showSound, usedBy } = this.#shell;
    if (user === "object" && kind && id && showObject) return () => showObject(kind, id);
    if ((user === "trigger" || user === "variable") && id && usedBy)
      return () => usedBy.show(Number(id));
    if (user === "sound" && id && showSound) return () => showSound(Number(id));
    const page = pages[user];
    return page ? () => this.#shell.show(page) : null;
  }

  readonly facts = (): Fact[] => {
    const { files } = this.table;
    if (!files || files.length === 0) return [];
    const value = tCount("imports.count", files.length, { size: sizeText(sizeOf(files)) });
    return [{ name: t("imports.fact"), value }];
  };
}
