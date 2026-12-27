import {
  type ChosenFile,
  errorText,
  importRules,
  inSystemDialog,
  isRefusal,
  type LeftImport,
  part,
} from "../bridge/index.ts";
import { type Shell, sayWhy, t, tCount } from "../controls/index.ts";
import { dropped, type Found } from "./dropped.ts";
import type { FilesTable } from "./filesTable.svelte.ts";
import type { Questions } from "./questions.svelte.ts";
import { fileOf } from "./table.ts";

const messages = part("imports");

const defaultFolder = importRules.folder.replace(/\\$/, "");

/** Bringing files of the user's into the map, or into the place of one that it has. */
export class Importing {
  /** What is being brought in, for as long as it takes. */
  busy = $state("");
  readonly #shell: Shell;
  readonly #table: FilesTable;
  readonly #questions: Questions;

  constructor(shell: Shell, table: FilesTable, questions: Questions) {
    this.#shell = shell;
    this.#table = table;
    this.#questions = questions;
  }

  /** The folder that files go to which are imported now. */
  get #into(): string {
    return this.#table.folder || defaultFolder;
  }

  readonly files = async (): Promise<void> =>
    this.#table.goTo(await this.#choosing({ folder: false, into: this.#into }));
  readonly folder = async (): Promise<void> =>
    this.#table.goTo(await this.#choosing({ folder: true, into: this.#into }));

  /** Imports files of some kinds for another page, which does not show the folder open here. */
  readonly bringFor = async (extensions: readonly string[]): Promise<string[]> => [
    ...(await this.#choosing({ folder: false, into: defaultFolder, extensions })),
  ];

  /** Has the user choose what comes in, and gives the paths that it got. */
  #choosing(what: Wanted): Promise<readonly string[]> {
    return this.#questions.withPath(
      {
        title: what.folder ? t("imports.importFolder.title") : t("imports.importFiles.title"),
        action: t("imports.import"),
        hint: t("imports.pathHint"),
      },
      async (path) => {
        const found = await this.#look(what, path);
        return this.#bring(
          found.map(({ path, source }) => ({ path, read: async () => ({ source }) })),
        );
      },
      [],
    );
  }

  /** What the user chooses on the computer, or what is at the path they typed; none when they gave up. */
  async #look({ folder, into, extensions }: Wanted, path: string | null): Promise<ChosenFile[]> {
    const choose = () =>
      messages.choose({
        folder,
        into,
        paths: path === null ? null : [path],
        ...(extensions ? { extensions: [...extensions] } : {}),
      });
    const found = await (path === null ? inSystemDialog(choose) : choose());
    if (found?.length === 0) {
      const kinds = extensions?.join(", ");
      this.#shell.say(kinds ? t("imports.onlyKinds", { kinds }) : t("imports.nothingFound"), {
        warn: kinds !== undefined,
      });
    }
    return found ?? [];
  }

  /** Takes what was dropped on the page into a folder. */
  async drop(data: DataTransfer, folder = this.#into): Promise<void> {
    try {
      const found = await dropped(data, folder);
      if (found.length === 0) this.#shell.say(t("imports.nothingFound"));
      await this.#table.goTo(await this.#bring(found));
    } catch (error) {
      sayWhy(this.#shell, error);
    }
  }

  /** Imports files, and gives the paths of those that the map has now. */
  async #bring(found: readonly Found[]): Promise<readonly string[]> {
    if (found.length === 0) return [];
    await this.#table.caughtUp();
    const there = new Set(this.#table.files?.map(({ path }) => path.toLowerCase()));
    const isThere = ({ path }: Found) => there.has(path.toLowerCase());
    const taken = found.filter(isThere).map(({ path }) => path);
    const replace = taken.length > 0 ? await this.#questions.askTaken(taken) : false;
    if (replace === null) return [];
    const wanted = replace ? found : found.filter((file) => !isThere(file));
    if (wanted.length === 0) return [];
    const left: LeftImport[] = [];
    let added: readonly string[] = [];
    try {
      const files = await this.#read(wanted, left);
      this.busy = tCount("imports.importing", files.length);
      const done = await messages.add({ files, replace });
      left.push(...done.left);
      added = done.added;
      if (added.length > 0) this.#shell.say(tCount("imports.imported", added.length));
    } catch (error) {
      sayWhy(this.#shell, error);
    } finally {
      this.busy = "";
    }
    if (left.length > 0) {
      this.#questions.ask({ about: "left", title: t("imports.left.notImported"), left });
    }
    return added;
  }

  /** Reads files one after the other. Those that cannot be read come to `left`. */
  async #read(wanted: readonly Found[], left: LeftImport[]) {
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
    return files;
  }

  /** Puts another file's content in the place of the one chosen. */
  readonly replace = async (): Promise<void> => {
    const [file] = this.#table.chosen;
    if (file) await this.#replace(file.path);
  };

  /** Puts a file in the place of one for another page, which knows what kinds can stand there. */
  readonly replaceFor = (path: string, extensions: readonly string[]): Promise<boolean> =>
    this.#replace(path.replaceAll("/", "\\"), extensions);

  #replace(path: string, extensions?: readonly string[]): Promise<boolean> {
    return this.#questions.withPath(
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
          const types = { now: now ?? "", other: other ?? "" };
          this.#shell.say(t("imports.otherType", types), { warn: true });
          return false;
        }
        const { source } = chosen;
        const { left } = await messages.add({ files: [{ path, source }], replace: true });
        const [refused] = left;
        if (refused) this.#shell.say(refused.reason, { warn: true });
        else this.#shell.say(t("imports.replaced", { name: fileOf(path) }));
        return !refused;
      },
      false,
    );
  }
}

/** What the user is to choose: files or a folder, for a folder of the map, and only files of some kinds. */
type Wanted = { folder: boolean; into: string; extensions?: readonly string[] | undefined };
