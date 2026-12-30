/** The files that can become a sound of the map, as the rows of a tree of their folders. */
import type { GameSound } from "../bridge/index.ts";

export type FolderRow = {
  folder: true;
  /** Its path, with `/` between the folders. */
  path: string;
  name: string;
  depth: number;
  open: boolean;
  /** How many files are in it and its folders. */
  count: number;
};
export type FileRow = {
  folder: false;
  path: string;
  name: string;
  depth: number;
  /** What the game plays it by; "" for nothing. */
  label: string;
};
export type Row = FolderRow | FileRow;

type Folder = { path: string; folders: Map<string, Folder>; files: FileRow[]; count: number };

const { compare } = new Intl.Collator("en", { numeric: true, sensitivity: "base" });

/** A path to compare: the game finds a sound whatever slashes, letters and extension its path has. */
export function plainOf(path: string): string {
  return path
    .replaceAll("\\", "/")
    .replace(/\.[^./]*$/, "")
    .toLowerCase();
}

/** The folders a file is in, the outermost first, by their paths. */
export function foldersOf(path: string): string[] {
  const names = path.split(/[\\/]/).slice(0, -1);
  return names.map((_, at) => names.slice(0, at + 1).join("/"));
}

/** Whether each word of a text is in the path of a file or in what the game plays it by. */
export function isFound({ path, label }: GameSound, text: string): boolean {
  const all = `${path}\n${label}`.replaceAll("\\", "/").toLowerCase();
  return text
    .toLowerCase()
    .replaceAll("\\", "/")
    .split(/\s+/)
    .every((word) => all.includes(word));
}

/** The rows of some files: in each folder that is open its folders first, and then its files. */
export function rowsOf(files: readonly GameSound[], isOpen: (folder: string) => boolean): Row[] {
  const top: Folder = { path: "", folders: new Map(), files: [], count: 0 };
  for (const { path, label } of files) {
    const around = foldersOf(path);
    let folder = top;
    for (const each of around) {
      folder.count++;
      let inner = folder.folders.get(each.toLowerCase());
      if (!inner) {
        inner = { path: each, folders: new Map(), files: [], count: 0 };
        folder.folders.set(each.toLowerCase(), inner);
      }
      folder = inner;
    }
    folder.count++;
    folder.files.push({
      folder: false,
      path,
      name: lastOf(path),
      depth: around.length,
      label,
    });
  }

  const rows: Row[] = [];
  const add = (folder: Folder, depth: number) => {
    const inner = [...folder.folders.values()].sort((a, b) => compare(a.path, b.path));
    for (const each of inner) {
      const { path, count } = each;
      const open = isOpen(path);
      rows.push({ folder: true, path, name: lastOf(path), depth, open, count });
      if (open) add(each, depth + 1);
    }
    rows.push(...folder.files.sort((a, b) => compare(a.name, b.name)));
  };
  add(top, 0);
  return rows;
}

/**
 * The place of a file among the rows, -1 for none. A map can write the path of a sound in other letters than its file has, or with
 * another extension, as the game finds it all the same.
 */
export function rowOf(rows: readonly Row[], path: string): number {
  const by = (same: (path: string) => string) =>
    rows.findIndex((row) => !row.folder && same(row.path) === same(path));
  const own = by((path) => path.toLowerCase());
  return own < 0 ? by(plainOf) : own;
}

/** The last part of a path. */
export function lastOf(path: string): string {
  return path.slice(Math.max(path.lastIndexOf("/"), path.lastIndexOf("\\")) + 1);
}
