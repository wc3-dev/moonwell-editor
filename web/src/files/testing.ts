import type {
  ChosenFile,
  FileUse,
  ImportedFile,
  ImportKind,
  MapState,
  MovedImport,
  NewImport,
} from "../bridge/index.ts";
import { answered, FakeCore, mapAt, refused } from "../bridge/testing.ts";

/** For the tests of the files' page: a core with a few files, and what makes one. */

const kinds: Record<string, ImportKind> = {
  mdx: "model",
  blp: "picture",
  png: "picture",
  dds: "picture",
  mp3: "sound",
  txt: "text",
};

/** A file of the map by its path, as the core tells of it. */
export function fileAt(path: string, size: number | null = 1024): ImportedFile {
  const [, mode, locale, name = path] =
    /^(?:_(HD|DE)\.w3mod\\)?(?:_Locales\\(\w{4})\.w3mod\\)?(.*)$/.exec(path) ?? [];
  return {
    path,
    name,
    mode: mode === "HD" ? "hd" : mode === "DE" ? "de" : "any",
    teen: false,
    locale: locale ?? "",
    kind: kinds[name.split(".").at(-1) ?? ""] ?? "other",
    size,
  };
}

const pathOf = ({ name, mode, locale }: ImportedFile): string =>
  [
    mode === "any" ? "" : `_${mode.toUpperCase()}.w3mod\\`,
    locale && `_Locales\\${locale}.w3mod\\`,
    name,
  ].join("");

export const useOf = (more: Partial<FileUse> = {}): FileUse => ({
  user: "object",
  file: "war3mapImported\\BTNSword.blp",
  name: "Footman",
  field: "Icon - Game Interface",
  kind: "unit",
  id: "hfoo",
  follows: true,
  ...more,
});

/** A core with a map whose files it lists, adds, moves and removes as the real one does. */
export class ImportsCore {
  files: ImportedFile[];
  problem: string | null = null;
  /** The paths that the game has a file at. */
  readonly ofGame = new Set<string>();
  /** Whether the next question finds that the files can be edited after all. */
  frees = false;
  /** What names a file, by its path. */
  uses: Record<string, FileUse[]> = {};
  /** What the next move leaves behind. */
  behind: FileUse[] = [];
  /** What the user chooses in the system's dialog; null for nothing, undefined where the core has no window. */
  chosen: ChosenFile[] | null | undefined = [];
  readonly core: FakeCore;
  #version = 1;
  #uploads = 0;

  constructor(...paths: string[]) {
    this.files = paths.map((path) => fileAt(path));
    this.core = new FakeCore(({ command, args }) => this.#answer(command, args));
  }

  get state(): MapState {
    const imports = { version: this.#version, changes: this.#version - 1 };
    return {
      dirty: false,
      canUndo: false,
      canRedo: false,
      title: null,
      options: null,
      parts: { imports },
    };
  }

  /** What the page asked by a command, in order. */
  asked(command: string): unknown[] {
    return this.core.asked.filter((each) => each.command === command).map(({ args }) => args);
  }

  /** Moves files on the core's own, as an undo does. */
  rename(before: string, now: string): void {
    this.files = this.files.map((file) =>
      file.name.startsWith(before) ? fileAt(now + file.name.slice(before.length)) : file,
    );
    this.core.tell(this.#edited());
  }

  #answer(command: string, args: unknown) {
    switch (command) {
      case "map.open":
        return answered(mapAt("C:\\Maps\\Sample"), this.#changed());
      case "map.current":
        return answered({ map: mapAt("C:\\Maps\\Sample"), state: this.state });
      case "settings.write":
        return answered();
      case "imports.list":
        if (this.frees && this.problem !== null) {
          this.problem = null;
          return answered(
            { files: this.files, problem: null, folder: "war3mapImported\\" },
            this.#edited(),
          );
        }
        return answered({ files: this.files, problem: this.problem, folder: "war3mapImported\\" });
      case "imports.uses":
        return answered(
          (args as { paths: string[] }).paths.map((path) => ({
            path,
            uses: this.uses[path] ?? [],
            ofGame: this.ofGame.has(path),
          })),
        );
      case "imports.choose": {
        const { paths, into } = args as { paths: string[] | null; into: string };
        if (paths) {
          return answered(
            paths.map((source) => ({ source, path: `${into}\\${source.split("\\").at(-1)}` })),
          );
        }
        return this.chosen === undefined ? refused("noDialogs") : answered(this.chosen);
      }
      case "imports.upload":
        return answered((args as { upload?: number }).upload ?? ++this.#uploads);
      case "imports.add":
        return this.#add(args as { files: NewImport[]; replace: boolean });
      case "imports.move":
        return this.#move((args as { files: MovedImport[] }).files);
      case "imports.remove": {
        const { paths } = args as { paths: string[] };
        this.files = this.files.filter(({ path }) => !paths.includes(path));
        return answered(null, this.#edited());
      }
      case "imports.export": {
        const { paths, file, folder } = args as { paths: string[]; file?: string; folder?: string };
        const path = file ?? folder;
        if (path) return answered({ path, left: [] });
        return this.chosen === undefined
          ? refused("noDialogs")
          : answered({ path: `C:\\Out\\${paths.length}`, left: [] });
      }
    }
  }

  #add({ files, replace }: { files: NewImport[]; replace: boolean }) {
    const has = (path: string) => this.files.some((file) => file.path === path);
    const added = files.filter(({ path }) => replace || !has(path)).map(({ path }) => path);
    const left = files
      .filter(({ path }) => !added.includes(path))
      .map(({ path }) => ({ path, taken: true, reason: "There is one." }));
    this.files = [
      ...this.files.filter(({ path }) => !added.includes(path)),
      ...added.map((path) => fileAt(path)),
    ].sort((a, b) => a.path.localeCompare(b.path));
    return answered({ added, left }, this.#edited());
  }

  #move(moved: MovedImport[]) {
    const paths: string[] = [];
    const files = [...this.files];
    for (const { path, name, mode, teen, locale } of moved) {
      const at = files.findIndex((file) => file.path === path);
      const file = files[at];
      if (!file) return refused("noFile");
      const now = {
        ...file,
        name: name ?? file.name,
        mode: mode ?? file.mode,
        teen: teen ?? file.teen,
        locale: locale ?? file.locale,
      };
      now.path = pathOf(now);
      if (now.path !== path && files.some((other) => other.path === now.path)) {
        return refused("pathTaken", `The map has ${now.path} already.`);
      }
      files[at] = now;
      paths.push(now.path);
    }
    this.files = files;
    const { behind } = this;
    this.behind = [];
    return answered({ paths, behind }, this.#edited());
  }

  #changed() {
    return { event: "map.changed", payload: this.state };
  }

  #edited() {
    this.#version++;
    return this.#changed();
  }
}
