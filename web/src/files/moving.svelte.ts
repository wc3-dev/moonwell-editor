import { type ImportedFile, type ImportMode, part } from "../bridge/index.ts";
import { type Shell, sayWhy, tCount } from "../controls/index.ts";
import type { FilesTable } from "./filesTable.svelte.ts";
import type { Questions } from "./questions.svelte.ts";
import { fileOf, folderOf, inFolder } from "./table.ts";
import { onceEach } from "./uses.ts";

const messages = part("imports");

/** What changes of where files are; what is left out stays. */
export type Place = { folder?: string; mode?: ImportMode; teen?: boolean; locale?: string };

/** Giving the files of the map other paths, which what names them follows. */
export class Moving {
  /** The file or the folder whose name is in a box to change. */
  renaming = $state.raw<{ file: string } | { folder: string } | null>(null);
  readonly #shell: Shell;
  readonly #table: FilesTable;
  readonly #questions: Questions;

  constructor(shell: Shell, table: FilesTable, questions: Questions) {
    this.#shell = shell;
    this.#table = table;
    this.#questions = questions;
  }

  /** Gives a file another name of its own, as it is typed. It stays in its folder. False when it was refused. */
  setName({ path, name }: ImportedFile, typed: string): Promise<boolean> {
    return this.#move([{ path, name: inFolder(folderOf(name), typed.trim()) }]);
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
  async into(folder: string): Promise<void> {
    const files = this.#table.chosen.filter(({ name }) => folderOf(name) !== folder);
    if (files.length === 0) return;
    const moved = files.map(({ path, name }) => ({ path, name: inFolder(folder, fileOf(name)) }));
    if (await this.#move(moved, false)) {
      this.#shell.say(tCount("imports.moved", files.length, { folder }));
    }
  }

  /** Has the user type another name for the file chosen. */
  readonly rename = (): void => {
    const { chosen } = this.#table;
    const [file] = chosen;
    if (file && chosen.length === 1) this.renaming = { file: file.path };
  };

  /** Gives the file or the folder that is renamed the name typed; null when the user gave it up. */
  async renamed(name: string | null): Promise<void> {
    const { renaming } = this;
    this.renaming = null;
    const typed = name?.trim();
    if (!renaming || !typed) return;
    if ("folder" in renaming) {
      await this.#renameFolder(renaming.folder, typed);
      return;
    }
    const file = this.#table.files?.find(({ path }) => path === renaming.file);
    if (file) await this.setName(file, typed);
  }

  async #renameFolder(folder: string, typed: string): Promise<void> {
    const now = inFolder(folderOf(folder), plainFolder(typed));
    const moved = this.#table.allIn(folder).map(({ path, name }) => ({
      path,
      name: now + name.slice(folder.length),
    }));
    const { map } = this.#shell;
    if ((await this.#move(moved, false)) && map?.id === this.#shell.map?.id) {
      this.#table.followFolder(folder, now);
    }
  }

  /** @param follow Whether the page goes to where the files are now, if the user has not gone on meanwhile. */
  async #move(
    files: Parameters<typeof messages.move>[0]["files"],
    follow = true,
  ): Promise<boolean> {
    const { map } = this.#shell;
    const { moment } = this.#table;
    try {
      const { paths, behind } = await messages.move({ files });
      // The core gives the new paths in the order it was given the files.
      const moved = new Map(files.map(({ path }, at) => [path, paths[at] ?? path]));
      const followed = this.#table.followChosen(moved, follow ? moment : null);
      if (follow) await followed;
      if (map?.id !== this.#shell.map?.id) return true;
      if (behind.length > 0) this.#questions.ask({ about: "behind", uses: onceEach(behind) });
      return true;
    } catch (error) {
      sayWhy(this.#shell, error);
      return false;
    }
  }
}

/** A folder as it is typed, without the slashes around it. */
const plainFolder = (folder: string): string =>
  folder
    .trim()
    .replaceAll("/", "\\")
    .replace(/^\\+|\\+$/g, "");
