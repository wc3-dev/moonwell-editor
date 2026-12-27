/** The rows of the trigger tree, and where one of them goes that is dragged. */
import type { TreeItem } from "../bridge/index.ts";

/** Where the user is: in the tree at the side, or on the stage, with its grid of cards or one trigger. */
export type Zone = "tree" | "grid";

/**
 * What a rename or a delete acts on: what is selected, but never the map. On the grid only a card: a category selected there is
 * the one that shows, which a click beside the cards leaves selected.
 */
export function actedOn(
  item: TreeItem | null,
  zone: Zone,
  category: number | null,
): TreeItem | null {
  if (!item || item.kind === "root") return null;
  return zone === "grid" && item.id === category ? null : item;
}

/** One row of the tree. */
export type TreeRow = { item: TreeItem; depth: number; children: boolean };

/**
 * The rows to show, in the map's order: the map, then what is in each open category. With a filter, every item whose name
 * has it and the categories around it, open or not.
 */
export function treeRows(
  items: readonly TreeItem[],
  isOpen: (item: TreeItem) => boolean,
  filter: string,
): TreeRow[] {
  const inside = Map.groupBy(items, (item) => item.parent);
  const wanted = filter.trim().toLowerCase();
  const matches = (item: TreeItem): boolean =>
    item.name.toLowerCase().includes(wanted) || (inside.get(item.id) ?? []).some(matches);

  const rows: TreeRow[] = [];
  const add = (item: TreeItem, depth: number): void => {
    const children = inside.get(item.id) ?? [];
    rows.push({ item, depth, children: children.length > 0 });
    if (wanted === "" && item.kind !== "root" && !isOpen(item)) return;
    for (const child of children) {
      if (wanted === "" || matches(child)) add(child, depth + 1);
    }
  };
  const root = items.find((item) => item.kind === "root");
  if (root) add(root, 0);
  return rows;
}

/** Where on a row of the tree a drag points: above it, below it, or into a category. */
export type DropPlace = "before" | "after" | "inside";

/**
 * Where an item goes that is dropped: a category, and its place there once it is taken out. `shows` is what tells of it on the row
 * that it is dropped on.
 */
export type TreeDrop = { parent: number; index: number; shows: DropPlace };

/** What a drag at a height of a row means: the middle of a category is inside it. */
export function dropPlaceAt(y: number, height: number, holds: boolean): DropPlace {
  if (!holds) return y < height / 2 ? "before" : "after";
  if (y < height / 4) return "before";
  return y > (height * 3) / 4 ? "after" : "inside";
}

/**
 * Where an item goes that is dropped at a place of another; null when it cannot go there: into itself, or anything but a
 * category right under the map, where World Editor's files have nothing else. Below an open category is its first place, and
 * between two of those right under the map all else goes into the one that it is dropped on.
 */
export function treeDrop(
  items: readonly TreeItem[],
  dragged: TreeItem,
  target: TreeItem,
  place: DropPlace,
  isOpen: (item: TreeItem) => boolean,
): TreeDrop | null {
  if (dragged.kind === "root") return null;
  const byId = new Map(items.map((item) => [item.id, item]));
  for (let at: TreeItem | undefined = target; at; at = byId.get(at.parent ?? -1)) {
    if (at.id === dragged.id) return null;
  }

  const inside = (parent: number) =>
    items.filter((item) => item.parent === parent && item.id !== dragged.id);
  const atEnd = (parent: number): TreeDrop => ({
    parent,
    index: inside(parent).length,
    shows: "inside",
  });
  if (target.kind === "root" || target.parent === null) {
    if (dragged.kind !== "category") return null;
    return place === "after" ? { parent: target.id, index: 0, shows: place } : atEnd(target.id);
  }

  const holds = target.kind === "category";
  if (holds && place === "inside") return atEnd(target.id);
  if (holds && place === "after" && isOpen(target) && inside(target.id).length > 0) {
    return { parent: target.id, index: 0, shows: place };
  }
  if (byId.get(target.parent)?.kind === "root" && dragged.kind !== "category") {
    return holds ? atEnd(target.id) : null;
  }
  const index = inside(target.parent).findIndex((item) => item.id === target.id);
  return { parent: target.parent, index: place === "before" ? index : index + 1, shows: place };
}
