/** What stands on the map, by its kind and then its type. */
import type { PlacedThing, ThingKind } from "../../bridge/index.ts";

/** The things of one type. */
export type TypeGroup = {
  kind: ThingKind;
  typeId: string;
  name: string;
  /** Their numbers, the lowest first. */
  numbers: number[];
};

/** The types on the map of each kind, by their names. */
export type Groups = ReadonlyMap<ThingKind, readonly TypeGroup[]>;

export function groupsOf(things: Iterable<PlacedThing>): Groups {
  const kinds = new Map<ThingKind, Map<string, TypeGroup>>();
  for (const { kind, typeId, name, number } of things) {
    let types = kinds.get(kind);
    if (!types) {
      types = new Map();
      kinds.set(kind, types);
    }
    const group = types.get(typeId);
    if (group) group.numbers.push(number);
    else types.set(typeId, { kind, typeId, name, numbers: [number] });
  }
  return new Map([...kinds].map(([kind, types]) => [kind, sorted([...types.values()])]));
}

function sorted(groups: TypeGroup[]): TypeGroup[] {
  for (const { numbers } of groups) numbers.sort((a, b) => a - b);
  return groups.sort((a, b) => a.name.localeCompare(b.name) || a.typeId.localeCompare(b.typeId));
}
