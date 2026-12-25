import {
  address,
  FromMap,
  type Kind,
  type ListOf,
  objectRules,
  part,
  readings,
  type TreeEntry,
} from "../bridge/index.ts";
import type { Shell } from "../controls/index.ts";
import { settings } from "../settings/index.ts";
import { type Listed, searchIn } from "./search.ts";

/** Every object of the open map and the game, by kind: its name, icon and folder. The page has one of these. */
export class ObjectLists {
  readonly #trees: FromMap<{ kind: Kind }, TreeEntry[]>;
  // What shows objects follows their list, and not every change of the map.
  readonly #lists = new Map<Kind, () => TreeEntry[] | null>();
  // Each list's objects by their id, made when one is looked for.
  readonly #byId = new WeakMap<TreeEntry[], Map<string, TreeEntry>>();

  constructor(shell: Pick<Shell, "map">) {
    this.#trees = new FromMap(shell, ["objects"], part("objects").tree);
    for (const kind of objectRules.kinds) {
      const list = $derived(this.#trees.get({ kind }));
      this.#lists.set(kind, () => list);
    }
  }

  /** A kind's objects in the order the tree has them; null until they are there. */
  of(kind: Kind): TreeEntry[] | null {
    return this.#lists.get(kind)?.() ?? null;
  }

  /** Those the user picks from: without the ones World Editor does not show, unless the settings say so. */
  shown(kind: Kind): TreeEntry[] | null {
    const all = this.of(kind);
    return settings.showHidden ? all : (all?.filter((entry) => !entry.hidden) ?? null);
  }

  /** Why a kind's objects could not be read; "" when they could. */
  problem(kind: Kind): string {
    return this.#trees.problem({ kind });
  }

  /** An object by its id; undefined when there is none, or its kind's list is not there yet. */
  find(kind: Kind, id: string): TreeEntry | undefined {
    const all = this.of(kind);
    if (!all) return undefined;
    let byId = this.#byId.get(all);
    if (!byId) {
      byId = new Map(all.map((entry) => [entry.id, entry]));
      this.#byId.set(all, byId);
    }
    return byId.get(id);
  }

  /** The object an id stands for in a field that holds a list of objects, or one. */
  findIn(listOf: ListOf | null, id: string): Listed | undefined {
    for (const kind of kindsOf(listOf)) {
      const entry = this.find(kind, id);
      if (entry) return { kind, entry };
    }
    return undefined;
  }

  /** The objects of some kinds that a text finds, best first. `others` are searched with them. */
  search(
    kinds: readonly Kind[],
    text: string,
    limit: number,
    others: readonly Listed[] = [],
  ): Listed[] {
    const objects = kinds.flatMap((kind) =>
      (this.shown(kind) ?? []).map((entry) => ({ kind, entry })),
    );
    return searchIn([...others, ...objects], text, limit);
  }

  /** Ends once a kind's list is as the map is now. */
  async caughtUp(kind: Kind): Promise<void> {
    await this.#trees.caughtUp({ kind });
  }
}

/** The kinds of the objects a field's list holds. */
export function kindsOf(listOf: ListOf | null): readonly Kind[] {
  return (listOf && objectRules.listKinds[listOf]) ?? [];
}

/** The path of an object's icon, as the graphics mode has it; "" for one without. */
export function iconPath(entry: TreeEntry): string {
  return entry.iconModes?.[settings.graphicsMode] ?? entry.icon;
}

/** The address of a picture of the map's or the game's, by its path; "" for none. */
export function iconAddress(path: string): string {
  if (!path) return "";
  return `${address("assets", "icon", { path, mode: settings.graphicsMode })}&read=${readings()}`;
}
