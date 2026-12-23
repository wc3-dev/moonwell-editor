import { address, FromMap, type Kind, part, type TreeEntry } from "../bridge/index.ts";
import { graphics, type Shell } from "../controls/index.ts";

/** Every object of the open map and the game, by kind: its name, icon and folder. The page has one of these. */
export class ObjectLists {
  readonly #trees: FromMap<{ kind: Kind }, TreeEntry[]>;

  constructor(shell: Pick<Shell, "map">) {
    this.#trees = new FromMap(shell, ["objects"], part("objects").tree);
  }

  /** A kind's objects in the order the tree has them; null until they are there. */
  of(kind: Kind): TreeEntry[] | null {
    return this.#trees.get({ kind });
  }

  /** Why a kind's objects could not be read; "" when they could. */
  problem(kind: Kind): string {
    return this.#trees.problem({ kind });
  }
}

/** The address of an object's icon; "" for one without. */
export function iconOf(entry: TreeEntry): string {
  const { mode } = graphics;
  const path = entry.iconModes?.[mode] ?? entry.icon;
  return path && address("assets", "icon", { path, mode });
}
