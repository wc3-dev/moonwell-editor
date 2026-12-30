import type { Kind, TreeEntry } from "../bridge/index.ts";

/** An object of one of the lists. */
export type Listed = { kind: Kind; entry: TreeEntry };

/** An object's name with its suffix, as the tree shows them. */
export function fullName({ name, suffix }: Pick<TreeEntry, "name" | "suffix">): string {
  return suffix ? `${name} ${suffix}` : name;
}

/**
 * The objects a text finds, best first. Each of its words has to be in the object's id, its name or its folders. First comes
 * the object with that id, then those whose name starts with the first word, those whose name has every word, and the others.
 * Of two as good, the map's own is before the game's.
 */
export function searchIn(objects: Listed[], text: string, limit: number): Listed[] {
  const words = text.toLowerCase().split(/\s+/).filter(Boolean);
  const [first] = words;
  if (!first) return [];
  const whole = words.join(" ");

  const found = objects.flatMap((listed) => {
    const { entry } = listed;
    const name = fullName(entry).toLowerCase();
    const all = [entry.id, name, ...entry.path].join("\n").toLowerCase();
    if (!words.every((word) => all.includes(word))) return [];
    const rank = [
      entry.id.toLowerCase() === whole,
      name.startsWith(first),
      words.every((word) => name.includes(word)),
      true,
    ].indexOf(true);
    return [{ listed, name, rank: rank * 2 + (entry.baseId === null ? 1 : 0) }];
  });
  return found
    .sort((a, b) => a.rank - b.rank || compare(a.name, b.name))
    .slice(0, limit)
    .map(({ listed }) => listed);
}

function compare(a: string, b: string): number {
  return a < b ? -1 : a > b ? 1 : 0;
}
