/** The plan for another tileset, as its setting puts it together: each step gives another plan. */
import { type TilesetPlan, type TilesetView, toolRules } from "../../bridge/index.ts";
import { type Option, onlyIn, t } from "../../controls/index.ts";

/** The two lists a tileset has. */
export type TypeList = "tiles" | "cliffs";

/** Where a plan keeps what the ground gets for a type that is taken off a list. */
const replacements = { tiles: "replaceTiles", cliffs: "replaceCliffs" } as const;

/** The types in one of the map's lists, by their ids, each with how many corners have it. A map can list one twice. */
export function usesIn(view: Pick<TilesetView, TypeList>, list: TypeList): Map<string, number> {
  const uses = new Map<string, number>();
  for (const { id, corners } of view[list]) uses.set(id, (uses.get(id) ?? 0) + corners);
  return uses;
}

/** The plan that changes nothing, but that it lists each type once, as the core will. */
export function planOf(view: TilesetView): TilesetPlan {
  return {
    tileset: view.tileset,
    tiles: [...usesIn(view, "tiles").keys()],
    cliffs: [...usesIn(view, "cliffs").keys()],
    replaceTiles: {},
    replaceCliffs: {},
  };
}

/** Every type of the game's that one of the lists can have, by its id. */
export function typesOf(view: TilesetView, list: TypeList) {
  const all = list === "tiles" ? view.allTiles : view.allCliffs;
  return new Map(all.map((type) => [type.id, type]));
}

/** With the type at a place moved by so many places, as far as the list goes. */
export function moved(plan: TilesetPlan, list: TypeList, at: number, by: number): TilesetPlan {
  const ids = [...plan[list]];
  const [id] = ids.splice(at, 1);
  if (id === undefined || at + by < 0 || at + by > ids.length) return plan;
  ids.splice(at + by, 0, id);
  return { ...plan, [list]: ids };
}

/** With a type listed too. A cliff type brings the tile that the ground beside it shows. */
export function added(
  plan: TilesetPlan,
  list: TypeList,
  id: string,
  view: TilesetView,
): TilesetPlan {
  const withIt = listed(plan, list, id);
  const cliff = list === "cliffs" ? view.allCliffs.find((each) => each.id === id) : undefined;
  return cliff?.groundTile ? listed(withIt, "tiles", cliff.groundTile) : withIt;
}

/** With a type in a list, whose ground stays as it is: what it got instead goes, if the type was taken off before. */
function listed(plan: TilesetPlan, list: TypeList, id: string): TilesetPlan {
  const { [id]: _, ...others } = plan[replacements[list]];
  const ids = plan[list].includes(id) ? plan[list] : [...plan[list], id];
  return { ...plan, [list]: ids, [replacements[list]]: others };
}

/** With a type taken off, whose ground gets another: the first that is left, until one is picked. */
export function takenOff(plan: TilesetPlan, list: TypeList, id: string): TilesetPlan {
  const kept = plan[list].filter((each) => each !== id);
  const [first] = kept;
  return first === undefined ? plan : replaced({ ...plan, [list]: kept }, list, id, first);
}

/** With other ground in the place of a type taken off, and of those that were to become that one. */
export function replaced(plan: TilesetPlan, list: TypeList, id: string, by: string): TilesetPlan {
  const before = Object.entries({ ...plan[replacements[list]], [id]: by });
  const after = before.map(([from, to]) => [from, to === id ? by : to]);
  return { ...plan, [replacements[list]]: Object.fromEntries(after) };
}

/** What the ground gets for the types taken off that some of it has. */
export function replacementsIn(plan: TilesetPlan, list: TypeList, view: TilesetView) {
  const uses = usesIn(view, list);
  return Object.entries(plan[replacements[list]])
    .filter(([from]) => uses.get(from) && !plan[list].includes(from))
    .map(([from, to]) => ({ from, to }));
}

/**
 * The types to add to a list, each under the first tileset that has it. The plan's own tileset comes first. A cliff type whose tile
 * there is no room for is none of them.
 */
export function addable(plan: TilesetPlan, list: TypeList, view: TilesetView): Option[] {
  const left = typesOf(view, list);
  for (const id of plan[list]) left.delete(id);
  if (list === "cliffs" && plan.tiles.length >= toolRules.mostTiles) {
    for (const { id, groundTile } of view.allCliffs) {
      if (groundTile && !plan.tiles.includes(groundTile)) left.delete(id);
    }
  }
  const options: Option[] = [];
  const offer = (ids: Iterable<string>, group: string) => {
    for (const id of ids) {
      const type = left.get(id);
      if (type) {
        const badge = onlyIn(type.modes);
        options.push({ value: id, label: `${type.name} · ${id}`, group, badge });
      }
      left.delete(id);
    }
  };
  const isOwn = ({ letter }: { letter: string }) => Number(letter === plan.tileset);
  const tilesets = view.tilesets.toSorted((a, b) => isOwn(b) - isOwn(a));
  for (const tileset of tilesets) offer(tileset[list], tileset.name);
  offer([...left.keys()], t("terrain.tileset.others"));
  return options;
}
