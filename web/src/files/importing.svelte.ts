import {
  type ChosenFile,
  errorText,
  inSystemDialog,
  isRefusal,
  type LeftImport,
  type MapInfo,
  part,
} from "../bridge/index.ts";
import { type Shell, sayWhy, t, tCount } from "../controls/index.ts";
import { dropped, type Found } from "./dropped.ts";
import type { FilesTable } from "./filesTable.svelte.ts";
import type { Moving } from "./moving.svelte.ts";
import type { Questions } from "./questions.svelte.ts";
import { fileOf } from "./table.ts";

const messages = part("imports");

/** Bringing files of the user's into the map, or into the place of one that it has. */
export class Importing {
  /** What is being brought in, for as long as it takes. */
  busy = $state("");
  readonly #shell: Shell;
  readonly #table: FilesTable;
  readonly #questions: Questions;
  readonly #moving: Moving;

  constructor(shell: Shell, table: FilesTable, questions: Questions, moving: Moving) {
    this.#shell = shell;
    this.#table = table;
    this.#questions = questions;
    this.#moving = moving;
  }

  readonly files = (): Promise<void> => this.#here(false);
  readonly folder = (): Promise<void> => this.#here(true);

  /** The folder that a file goes in where the user says no other, also while the files do not show. */
  async #usualFolder(): Promise<string> {
    await this.#table.caughtUp();
    return this.#table.usualFolder;
  }

  /** Imports files or a folder into the folder open. */
  async #here(folder: boolean): Promise<void> {
    const { moment } = this.#table;
    const into = this.#table.folder || (await this.#usualFolder());
    await this.#show(await this.#choosing({ folder, into }), moment);
  }

  /** Goes to what came in, unless the user has gone on since a `moment`, or is about to type a name. */
  async #show(added: readonly string[], since: string): Promise<void> {
    if (!this.#moving.renaming) await this.#table.goTo(added, since);
  }

  /** Imports files of some kinds for another page, which does not show the folder open here. */
  readonly bringFor = async (extensions: readonly string[]): Promise<string[]> => [
    ...(await this.#choosing({ folder: false, into: await this.#usualFolder(), extensions })),
  ];

  /** Has the user choose what comes in, and gives the paths that it got. */
  #choosing(what: Wanted): Promise<readonly string[]> {
    const info = this.#shell.map?.info;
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
          info,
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

  /** Takes what was dropped on the page into a folder; "" for the usual one. */
  async drop(data: DataTransfer, folder = this.#table.folder): Promise<void> {
    const info = this.#shell.map?.info;
    const { moment } = this.#table;
    try {
      const found = await dropped(data, folder || this.#table.usualFolder);
      if (found.length === 0) this.#shell.say(t("imports.nothingFound"));
      await this.#show(await this.#bring(found, info), moment);
    } catch (error) {
      sayWhy(this.#shell, error);
    }
  }

  /**
   * Whether the open map is still the one that files were given for. Once it is saved as another one or read again too, the core has
   * nothing any more of what the page sent it.
   */
  async #isStill(info: MapInfo | undefined): Promise<boolean> {
    // The core answers this after a map that is on its way.
    while (this.#shell.opening) await part("map").current();
    return this.#shell.map?.info === info;
  }

  #sayEnded(): void {
    this.#shell.say(t("imports.ended"), { warn: true });
  }

  /**
   * Imports files, and gives the paths of those that the map has now. It ends, and says so, once that map is not open any more.
   * @param info The map that they were given for.
   */
  async #bring(found: readonly Found[], info: MapInfo | undefined): Promise<readonly string[]> {
    if (found.length === 0) return [];
    await this.#table.caughtUp();
    const there = new Set(this.#table.files?.map(({ path }) => path.toLowerCase()));
    const isThere = ({ path }: Found) => there.has(path.toLowerCase());
    const taken = found.filter(isThere).map(({ path }) => path);
    const replace = taken.length > 0 ? await this.#questions.askTaken(taken) : false;
    if (!(await this.#isStill(info))) {
      this.#sayEnded();
      return [];
    }
    if (replace === null) return [];
    const wanted = replace ? found : found.filter((file) => !isThere(file));
    if (wanted.length === 0) return [];
    const left: LeftImport[] = [];
    let added: readonly string[] = [];
    try {
      const files = await this.#read(wanted, left, info);
      if (!files) {
        this.#sayEnded();
        return [];
      }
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

  /** Reads files one after the other. Those that cannot be read come to `left`. Null once their map is not open any more. */
  async #read(wanted: readonly Found[], left: LeftImport[], info: MapInfo | undefined) {
    const files = [];
    for (const [at, { path, read }] of wanted.entries()) {
      this.busy = t("imports.reading", { at: at + 1, count: wanted.length });
      try {
        files.push({ path, ...(await read()) });
      } catch (error) {
        if (isRefusal(error, "noMap")) throw error;
        left.push({ path, taken: false, reason: errorText(error) });
      }
      if (!(await this.#isStill(info))) return null;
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
    const info = this.#shell.map?.info;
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
        if (!(await this.#isStill(info))) {
          this.#sayEnded();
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
