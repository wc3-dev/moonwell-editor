import type { FieldView, Kind, ObjectView } from "../bridge/index.ts";
import { t } from "../controls/index.ts";
import { idsOf } from "../fields/index.ts";
import { keyAt, type Placeholder } from "./placeholders.ts";

/** A value that a text can name. */
export type Value = {
  /** What the game calls it. */
  key: string;
  /** What the page calls it. */
  name: string;
  /** Whether there is one for each level, as `Dur1` and `Dur2`. */
  leveled: boolean;
};

/** An object whose values a text can name. */
export type Source = {
  /**
   * What a placeholder calls it. By the id of the object that a custom one is made from, the game shows that one's values (seen in 3.0.1
   * with a copy of Slow).
   */
  id: string;
  /** Its name; "" for the object whose text it is. */
  name: string;
  levels: number;
  values: Value[];
  /** What the values are, by their keys with the level in lower case: `dur1`. */
  numbers: ReadonlyMap<string, string>;
};

/** What the game calls an ability's fields, but for its data fields, which are DataA to DataI. */
const abilityFields: Record<string, Pick<Value, "key" | "name">> = {
  adur: { key: "Dur", name: t("tooltipValue.duration") },
  ahdu: { key: "HeroDur", name: t("tooltipValue.heroDuration") },
  acdn: { key: "Cool", name: t("tooltipValue.cooldown") },
  amcs: { key: "Cost", name: t("tooltipValue.mana") },
  aran: { key: "Rng", name: t("tooltipValue.range") },
  aare: { key: "Area", name: t("tooltipValue.area") },
};

type Made = {
  key: string;
  name: string;
  /** The fields it is made from. */
  fields: string[];
  make: (...numbers: number[]) => number;
};

/**
 * What a unit's and an item's text can name, which has no level (game facts, 2026-10-29; the game's own tooltips use them
 * too). A unit's damage is that of its first attack: the base and the dice, each of which rolls at least 1 and at most its
 * sides.
 */
const made: Partial<Record<Kind, Made[]>> = {
  unit: [
    { key: "realHP", name: t("tooltipValue.life"), fields: ["uhpm"], make: (life = 0) => life },
    {
      key: "regenHP",
      name: t("tooltipValue.regeneration"),
      fields: ["uhpr"],
      make: (regeneration = 0) => regeneration,
    },
    {
      key: "mindmg1",
      name: t("tooltipValue.leastDamage"),
      fields: ["ua1b", "ua1d"],
      make: (base = 0, dice = 0) => base + dice,
    },
    {
      key: "maxdmg1",
      name: t("tooltipValue.mostDamage"),
      fields: ["ua1b", "ua1d", "ua1s"],
      make: (base = 0, dice = 0, sides = 0) => base + dice * sides,
    },
  ],
  item: [
    { key: "uses", name: t("tooltipValue.charges"), fields: ["iuse"], make: (uses = 0) => uses },
  ],
};

/**
 * The values of an object that a text can name. A buff's own text can name none: every placeholder has a comma, at which the
 * game cuts it off.
 * @param name Its name, for another object than the one whose text it is.
 */
export function sourceOf(object: ObjectView, name = ""): Source {
  const { kind, id, levels } = object;
  const values = kind === "ability" ? ofAbility(object) : ofFields(object);
  return {
    id,
    name,
    levels,
    values: values.map(({ value }) => value),
    numbers: new Map(values.flatMap(({ numbers }) => numbers)),
  };
}

type Found = { value: Value; numbers: [string, string][] };

function ofAbility({ fields }: ObjectView): Found[] {
  const found = new Map<string, Found>();
  for (const field of fields) {
    const named = field.level > 0 ? abilityValue(field) : undefined;
    if (!named) continue;
    const { key } = named;
    const one = found.get(key) ?? { value: { ...named, leveled: true }, numbers: [] };
    one.numbers.push([keyAt(key, field.level).toLowerCase(), field.value]);
    found.set(key, one);
  }
  return [...found.values()];
}

function abilityValue({ id, data, label }: FieldView): Pick<Value, "key" | "name"> | undefined {
  const letter = "ABCDEFGHI"[data - 1];
  return letter ? { key: `Data${letter}`, name: label } : abilityFields[id];
}

function ofFields({ kind, fields }: ObjectView): Found[] {
  return (made[kind] ?? []).flatMap(({ key, name, fields: ids, make }) => {
    const numbers = ids.map((id) => Number(fields.find((field) => field.id === id)?.value));
    const number = make(...numbers);
    if (!Number.isFinite(number)) return [];
    const value = { key, name, leveled: false };
    return [{ value, numbers: [[key.toLowerCase(), String(number)]] }];
  });
}

/** What a value of an object is; undefined when it has none. */
export function numberAt(source: Source, key: string, level: number): string | undefined {
  return source.numbers.get(keyAt(key, level).toLowerCase());
}

/** The value of an object that a placeholder names, with the level it does. */
export function valueNamed(
  source: Source,
  { key, level }: Placeholder,
): { value: Value; level: number } | undefined {
  const wanted = key.toLowerCase();
  const whole = keyAt(key, level).toLowerCase();
  for (const value of source.values) {
    const own = value.key.toLowerCase();
    // A key that ends in a number (mindmg1) was read as a key and a level.
    if (own === (value.leveled ? wanted : whole))
      return { value, level: value.leveled ? level : 0 };
  }
  return undefined;
}

/** The abilities that a unit's or an item's fields list, whose values its text can name too. */
export function abilitiesOf({ fields }: ObjectView): string[] {
  const lists = fields.filter(({ type, listOf }) => type === "objectList" && listOf === "ability");
  return [...new Set(lists.flatMap(({ value }) => idsOf(value)))];
}
