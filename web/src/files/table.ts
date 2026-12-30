import type { ImportedFile, ImportKind, ImportMode } from "../bridge/index.ts";
import { t } from "../controls/index.ts";

/** The folders of the map's files, and which of the files show in what order. A folder is named as the files' names have it. */

/** What the table can be sorted by. */
export type Column = "name" | "folder" | "kind" | "mode" | "teen" | "locale" | "size";

export type Order = { by: Column; down: boolean };

/** What of the files shows. */
export type Shown = {
  /** The folder with all that is in it; "" for every file. */
  folder: string;
  /** A text in their paths. */
  filter: string;
  kind: ImportKind | null;
  mode: ImportMode | null;
  /** The language; "" for those that are for all. */
  locale: string | null;
};

/** A folder as a line of the tree. */
export type FolderLine = {
  /** Tells it from the others, whatever letter case its files have it in. */
  key: string;
  /** Its path, without a backslash at the end. */
  path: string;
  name: string;
  depth: number;
  /** How many files are in it, at any depth. */
  count: number;
  /** Whether what is in it shows; null for one with no folders in it. */
  open: boolean | null;
};

/** The folder of a file, by its path or its name; "" for none. */
export const folderOf = (path: string): string =>
  path.slice(0, Math.max(path.lastIndexOf("\\"), 0));

/** A file's own name, by its path. */
export const fileOf = (path: string): string => path.slice(path.lastIndexOf("\\") + 1);

/** A file's own name in a folder. */
export const inFolder = (folder: string, file: string): string =>
  folder ? `${folder}\\${file}` : file;

/** Whether a file is in a folder, at any depth. */
export const isIn = (name: string, folder: string): boolean =>
  folder === "" || name.toLowerCase().startsWith(`${folder.toLowerCase()}\\`);

const inOrder = new Intl.Collator("en", { numeric: true, sensitivity: "base" });

/** The folders with files in them, each before what is in it. */
export function foldersOf(
  files: readonly ImportedFile[],
  isClosed: (key: string) => boolean,
): FolderLine[] {
  const folders = new Map<string, FolderLine>();
  for (const { name } of files) {
    const parts = folderOf(name).split("\\").filter(Boolean);
    for (let depth = 0; depth < parts.length; depth++) {
      const path = parts.slice(0, depth + 1).join("\\");
      const key = path.toLowerCase();
      const folder = folders.get(key);
      if (folder) folder.count++;
      else folders.set(key, { key, path, name: parts[depth] ?? "", depth, count: 1, open: null });
    }
  }
  const all = [...folders.values()];
  const children = Map.groupBy(all, ({ key }) => folderOf(key));
  const lines: FolderLine[] = [];
  const add = (parent: string) => {
    const inside = children.get(parent) ?? [];
    for (const folder of inside.sort((a, b) => inOrder.compare(a.name, b.name))) {
      lines.push(folder);
      if (!children.has(folder.key)) continue;
      folder.open = !isClosed(folder.key);
      if (folder.open) add(folder.key);
    }
  };
  add("");
  return lines;
}

const values: Record<Column, (file: ImportedFile) => string | number> = {
  name: ({ name }) => fileOf(name),
  folder: ({ name }) => folderOf(name),
  kind: ({ kind }) => kindNames[kind],
  mode: ({ mode }) => ["any", "hd", "de"].indexOf(mode),
  teen: ({ teen }) => (teen ? 1 : 0),
  locale: ({ locale }) => locale,
  size: ({ size }) => size ?? -1,
};

/** The files that show, in their order. Those with the same value are in the order of their paths. */
export function rowsOf(
  files: readonly ImportedFile[],
  { folder, filter, kind, mode, locale }: Shown,
  { by, down }: Order,
): ImportedFile[] {
  const words = filter.toLowerCase().replaceAll("/", "\\").split(/\s+/).filter(Boolean);
  const rows = files.filter(
    (file) =>
      isIn(file.name, folder) &&
      (kind === null || file.kind === kind) &&
      (mode === null || file.mode === mode) &&
      (locale === null || file.locale === locale) &&
      words.every((word) => file.path.toLowerCase().includes(word)),
  );
  const value = values[by];
  const turn = down ? -1 : 1;
  return rows.sort((a, b) => {
    const [one, other] = [value(a), value(b)];
    const order =
      typeof one === "number" && typeof other === "number"
        ? one - other
        : inOrder.compare(`${one}`, `${other}`);
    return order * turn || inOrder.compare(a.path, b.path);
  });
}

/** What the page calls the types of files. */
export const kindNames: Record<ImportKind, string> = {
  model: t("imports.kind.model"),
  picture: t("imports.kind.picture"),
  sound: t("imports.kind.sound"),
  text: t("imports.kind.text"),
  aiScript: t("imports.kind.aiScript"),
  aiData: t("imports.kind.aiData"),
  preload: t("imports.kind.preload"),
  other: t("imports.kind.none"),
};

/** The graphics modes a file can be for. */
export const modes: { of: ImportMode; name: string }[] = [
  { of: "any", name: t("imports.mode.any") },
  { of: "hd", name: t("graphics.hd") },
  { of: "de", name: t("graphics.de") },
];

export const modeNames = Object.fromEntries(modes.map(({ of, name }) => [of, name])) as Record<
  ImportMode,
  string
>;

const languages = new Intl.DisplayNames(["en"], { type: "language", languageDisplay: "standard" });

/** A language by its code in the game: `deDE` is German (Germany). */
export const languageName = (locale: string): string =>
  languages.of(`${locale.slice(0, 2)}-${locale.slice(2)}`) ?? locale;

/** A number of bytes to read. */
export function sizeText(bytes: number): string {
  if (bytes < 1000) return t("imports.size.bytes", { size: bytes });
  const [size, key] =
    bytes < 1024 * 1000
      ? ([bytes / 1024, "imports.size.kilobytes"] as const)
      : ([bytes / 1024 ** 2, "imports.size.megabytes"] as const);
  return t(key, { size: size < 10 ? size.toFixed(1) : Math.round(size) });
}

/** How large some files are together. */
export const sizeOf = (files: readonly ImportedFile[]): number =>
  files.reduce((sum, { size }) => sum + (size ?? 0), 0);
