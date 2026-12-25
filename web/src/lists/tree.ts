/**
 * The rows of a kind's tree: the standard objects in World Editor's folders, then the map's custom objects in the same
 * folders (mdlsvensson, 2026-10-28). It is a flat list, because the tree draws only the rows in view.
 */
import type { Kind, TreeEntry } from "../bridge/index.ts";
import { t } from "../controls/index.ts";
import { fullName } from "./search.ts";

/** One row: a group that opens and closes (depth -1 for the headings Standard and Custom), or an object. */
export type Line =
  | { type: "group"; key: string; name: string; depth: number; open: boolean; count: number }
  | { type: "entry"; key: string; entry: TreeEntry; depth: number };

type Group = {
  name: string;
  key: string;
  groups: Map<string, Group>;
  entries: TreeEntry[];
  count: number;
};

/** The key of a kind's Custom heading. */
export function customKey(kind: Kind): string {
  return `${kind}:Custom`;
}

/** The key of a kind's Standard heading. */
export function standardKey(kind: Kind): string {
  return `${kind}:Standard`;
}

/** The folders an object is in under its heading: a custom object's path starts with the folder of the custom ones. */
function foldersOf(entry: TreeEntry): string[] {
  return isCustom(entry) ? entry.path.slice(1) : entry.path;
}

function isCustom(entry: TreeEntry): boolean {
  return entry.baseId !== null;
}

/** The keys of the groups an object is in, broadest first: what must be open for it to show. */
export function groupKeys(kind: Kind, entry: TreeEntry): string[] {
  const folders = foldersOf(entry);
  const start = isCustom(entry) ? `${customKey(kind)}/` : `${kind}:`;
  return [
    isCustom(entry) ? customKey(kind) : standardKey(kind),
    ...folders.map((_, depth) => start + folders.slice(0, depth + 1).join("/")),
  ];
}

/**
 * The tree's rows. `filter` keeps the objects whose id holds it, or whose name with its suffix does, ignoring case, and opens
 * every group while it is set; otherwise `isOpen` says which groups are open.
 */
export function treeLines(
  entries: TreeEntry[],
  kind: Kind,
  filter: string,
  isOpen: (key: string) => boolean,
): Line[] {
  const wanted = filter.trim().toLowerCase();
  const shown = wanted ? entries.filter((entry) => matches(entry, wanted)) : entries;
  const lines: Line[] = [];

  const addGroup = (group: Group, depth: number) => {
    const { key, name, count } = group;
    const open = wanted !== "" || isOpen(key);
    lines.push({ type: "group", key, name, depth, open, count });
    if (!open) return;
    for (const child of group.groups.values()) addGroup(child, depth + 1);
    for (const entry of group.entries) {
      lines.push({ type: "entry", key: `e:${entry.id}`, entry, depth: depth + 1 });
    }
  };

  // World Editor's Custom Units come after its Standard Units. A heading shows only with something under it (mdlsvensson,
  // 2026-10-27).
  const standard = shown.filter((entry) => !isCustom(entry));
  const custom = shown.filter(isCustom);
  if (standard.length > 0) addGroup(grouped(standard, kind, t("tree.standard")), -1);
  if (custom.length > 0) addGroup(grouped(custom, kind, t("tree.custom")), -1);
  return lines;
}

/** Objects of one heading in their folders. */
function grouped(entries: TreeEntry[], kind: Kind, heading: string): Group {
  const root = groupOf(heading, "");
  for (const entry of entries) {
    const [headingKey = "", ...keys] = groupKeys(kind, entry);
    root.key = headingKey;
    root.count++;
    let group = root;
    for (const [depth, name] of foldersOf(entry).entries()) {
      const child = group.groups.get(name) ?? groupOf(name, keys[depth] ?? "");
      group.groups.set(name, child);
      child.count++;
      group = child;
    }
    group.entries.push(entry);
  }
  return root;
}

function groupOf(name: string, key: string): Group {
  return { name, key, groups: new Map(), entries: [], count: 0 };
}

function matches(entry: TreeEntry, wanted: string): boolean {
  return [entry.id, fullName(entry)].some((text) => text.toLowerCase().includes(wanted));
}

/**
 * The object below (1) or above (-1) `selected` among the rows, skipping groups; the first object when `selected` is not
 * among them. Undefined past either end.
 */
export function nextObject(lines: Line[], selected: string | null, by: 1 | -1): string | undefined {
  const objects = lines.filter((line) => line.type === "entry");
  const at = objects.findIndex((line) => line.entry.id === selected);
  const next = at < 0 ? objects[0] : objects[at + by];
  return next?.entry.id;
}
