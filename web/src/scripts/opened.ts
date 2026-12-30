import type { TreeItem, TriggerItemKind } from "../bridge/index.ts";

/** Whether an item holds a script: the map's own, a custom script, and a trigger that is text. */
export function isScript({ kind }: { kind: TriggerItemKind }): boolean {
  return kind === "root" || kind === "script" || kind === "custom";
}

/** The scripts that are open, by their ids in the order the user opened them, and the one last shown. */
export type Opened = { ids: readonly number[]; shown: number | null };

/** With a script opened, and shown: a new one goes at the end, an open one stays where it is. */
export function withOpened({ ids }: Opened, id: number): Opened {
  return { ids: ids.includes(id) ? ids : [...ids, id], shown: id };
}

/** With the map's own script, which is always open and the first: it shows while no other does. */
export function withRoot({ ids, shown }: Opened, root: number): Opened {
  return { ids: [root, ...ids.filter((id) => id !== root)], shown: shown ?? root };
}

/** Without a script. When it was the one shown, the one after it shows, else the one before it. */
export function withClosed({ ids, shown }: Opened, id: number): Opened {
  return {
    ids: ids.filter((each) => each !== id),
    shown: shown === id ? besideOf(ids, id) : shown,
  };
}

/** Those the map still has. When the one shown is gone, it is as if the user closed it. */
export function stillThere(opened: Opened, items: ReadonlyMap<number, TreeItem>): Opened {
  // An ordinary trigger can have the id of a trigger that was text.
  const isThere = (id: number) => isScript(items.get(id) ?? { kind: "trigger" });
  const ids = opened.ids.filter(isThere);
  const { shown } = opened;
  if (shown === null || isThere(shown)) return { ids, shown };
  const around = opened.ids.filter((id) => id === shown || isThere(id));
  return { ids, shown: besideOf(around, shown) };
}

function besideOf(ids: readonly number[], id: number): number | null {
  const at = ids.indexOf(id);
  return ids[at + 1] ?? ids[at - 1] ?? null;
}
