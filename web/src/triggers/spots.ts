/** What of a function shows on the map: the things it names, the points it says, and what it would put there. */
import type { FunctionView, GivenValue, ParameterView } from "../bridge/index.ts";
import type { MapGhost, MapSpot } from "../controls/index.ts";
import { parametersOf } from "../functions/index.ts";

/** What shows on the map. */
export type Spots = { names: string[]; spots: MapSpot[]; ghosts: MapGhost[] };

export const noSpots: Spots = { names: [], spots: [], ghosts: [] };

/** What a parameter holds, as the core is given it. */
function givenOf({ kind, value, typed, function: made, index }: ParameterView): GivenValue | null {
  if (kind === "none") return null;
  if (index) return { kind, value, inside: [givenOf(index)] };
  return { kind, value: typed || value, inside: made && valuesOf(made) };
}

/** What the parameters of a function hold, in the order of the game's file and not that of the sentence. */
function valuesOf(function_: FunctionView): (GivenValue | null)[] {
  const values: (GivenValue | null)[] = [];
  for (const parameter of parametersOf(function_)) {
    values[Number(/\/p(\d+)$/.exec(parameter.path)?.[1] ?? 0)] = givenOf(parameter);
  }
  return Array.from(values, (value) => value ?? null);
}

/** The things on the map that a value names. */
function namesIn(value: GivenValue | null | undefined): string[] {
  if (!value) return [];
  if (value.kind === "variable" && value.value.startsWith("gg_")) return [value.value];
  return (value.inside ?? []).flatMap(namesIn);
}

/** The points that a value says by their coordinates. */
function pointsIn(value: GivenValue | null | undefined): { x: number; y: number }[] {
  const { inside } = value ?? {};
  if (!value || !inside) return [];
  if (value.kind !== "function" || value.value !== "Location") return inside.flatMap(pointsIn);
  const [x, y] = [inside[0], inside[1]].map((each) =>
    each?.kind === "value" ? Number(each.value) : Number.NaN,
  );
  return Number.isFinite(x) && Number.isFinite(y) ? [{ x: x ?? 0, y: y ?? 0 }] : [];
}

/** The place that a value is of, where the map alone says it: a point, or where something it names is. */
function spotOf(value: GivenValue | null | undefined): MapSpot | null {
  const [script] = namesIn(value);
  return pointsIn(value)[0] ?? (script ? { script } : null);
}

/** The functions that put something on the map, by which of their parameters says what. */
const makers: Record<
  string,
  {
    kind: MapGhost["kind"];
    type: number;
    at: number;
    count?: number;
    owner?: number;
    facing?: number;
  }
> = {
  CreateNUnitsAtLoc: { kind: "unit", count: 0, type: 1, owner: 2, at: 3, facing: 4 },
  CreateNUnitsAtLocFacingLocBJ: { kind: "unit", count: 0, type: 1, owner: 2, at: 3 },
  CreateItemLoc: { kind: "item", type: 0, at: 1 },
  CreateDestructableLoc: { kind: "destructable", type: 0, at: 1, facing: 2 },
};

/** The way a new unit faces unless something else is said, in degrees: to the south, as a building does. */
const south = 270;

function ghostsOf(name: string, values: readonly (GivenValue | null)[]): MapGhost[] {
  const maker = makers[name];
  if (!maker) return [];
  const { kind, type, at, count = -1, owner = -1, facing = -1 } = maker;
  const spot = spotOf(values[at]);
  const typeId = values[type]?.kind === "value" ? values[type].value : "";
  if (!spot || !typeId) return [];
  const typed = (index: number, other: number): number => {
    const value = values[index];
    return value?.kind === "value" && Number.isFinite(Number(value.value))
      ? Number(value.value)
      : other;
  };
  const player = /^Player(\d\d)$/.exec(values[owner]?.value ?? "")?.[1];
  return [
    {
      kind,
      typeId,
      owner: Number(player ?? 0),
      count: Math.max(typed(count, 1), 1),
      facing: typed(facing, south),
      at: spot,
    },
  ];
}

/** What of a whole function shows. */
export function spotsOfFunction(function_: FunctionView): Spots {
  const values = valuesOf(function_);
  return {
    names: values.flatMap(namesIn),
    spots: values.flatMap(pointsIn),
    ghosts: ghostsOf(function_.name, values),
  };
}

/** What of a value alone shows. */
export const spotsOfValue = (value: GivenValue | null): Spots => ({
  names: namesIn(value),
  spots: pointsIn(value),
  ghosts: [],
});
