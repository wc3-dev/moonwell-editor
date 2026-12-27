import type {
  PlacedThing,
  SharedProperties,
  ThingProperties,
  ThingValue,
} from "../../bridge/index.ts";

/** What there is to know of a Footman as World Editor places one, but for what `given` says. */
export function propertiesOf(given: Partial<ThingProperties> = {}): ThingProperties {
  return {
    number: 1,
    kind: "unit",
    typeId: "hfoo",
    name: "Footman",
    ref: "gg_unit_hfoo_0001",
    x: 0,
    y: 0,
    z: 0,
    facing: 270,
    scaleX: 1,
    scaleY: 1,
    scaleZ: 1,
    variation: 0,
    variations: 1,
    skin: "hfoo",
    fixedHeight: false,
    life: 100,
    owner: 0,
    health: -1,
    mana: -1,
    gold: 12500,
    acquisition: -1,
    level: 1,
    strength: 0,
    agility: 0,
    intelligence: 0,
    color: -1,
    waygate: -1,
    items: [],
    abilities: [],
    dropTable: -1,
    drops: [],
    random: null,
    ...given,
  };
}

/** Not the gold, the colour and the region: those are for mines, waygates and the like. */
const ofUnits: readonly ThingValue[] = [
  ...(["owner", "health", "mana", "acquisition", "items", "abilities", "drops"] as const),
];
const ofDoodads: readonly ThingValue[] = ["z", "scaleX", "scaleY", "scaleZ", "fixedHeight"];

/** The core's answer for some units of one type, which have these values. */
export const sharedOf = (
  given: Partial<ThingProperties> = {},
  more: Partial<SharedProperties> = {},
): SharedProperties => ({
  shown: propertiesOf(given),
  has: ["x", "y", "facing", ...ofUnits],
  differ: [],
  oneType: true,
  ...more,
});

/** The core's answer for some units and doodads as they stand on the map. */
export function sharedBy(things: readonly PlacedThing[]): SharedProperties {
  const all = things.map(({ scale, facing, fileFacing, ...thing }) => {
    const degrees = ((fileFacing ?? facing) * 180) / Math.PI;
    return propertiesOf({ ...thing, scaleX: scale, scaleY: scale, scaleZ: scale, facing: degrees });
  });
  const units = all.filter(({ kind }) => kind === "unit");
  const doodads = all.filter(({ kind }) => kind === "doodad");
  const differ = (some: ThingProperties[], name: "facing" | "owner" | "scaleX") =>
    new Set(some.map((each) => each[name])).size > 1 ? [name] : [];
  const [shown = propertiesOf()] = all;
  const [{ scaleX, scaleY, scaleZ } = shown] = doodads;
  return {
    shown: { ...shown, scaleX, scaleY, scaleZ },
    has: [
      ...(["x", "y", "facing"] as const),
      ...(units.length > 0 ? ofUnits : []),
      ...(doodads.length > 0 ? ofDoodads : []),
    ],
    differ: [...differ(all, "facing"), ...differ(units, "owner"), ...differ(doodads, "scaleX")],
    oneType: all.every(({ typeId }) => typeId === shown.typeId),
  };
}
