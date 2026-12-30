/**
 * Fields that roll dice, shown as one total (mdlsvensson, 2026-10-27): a unit's damage with each attack and its gold and lumber
 * bounties are a base and a number of dice with a number of sides, which the game shows as a range (Damage 12 - 13).
 */
import type { FieldView } from "../bridge/index.ts";

/** A total: its name, and the fields it is rolled from. */
export type Total = { label: string; base: FieldView; dice: FieldView; sides: FieldView };

/** The ids of the fields of each total. */
const totals = [
  { base: "ua1b", dice: "ua1d", sides: "ua1s" },
  { base: "ua2b", dice: "ua2d", sides: "ua2s" },
  { base: "ubba", dice: "ubdi", sides: "ubsi" },
  { base: "ulba", dice: "ulbd", sides: "ulbs" },
];

/** The totals of an object's fields; one that lacks a field is none. */
export function totalsOf(fields: readonly FieldView[]): Total[] {
  const find = (id: string) => fields.find((field) => field.id === id && field.level === 0);
  return totals.flatMap((ids) => {
    const [base, dice, sides] = [find(ids.base), find(ids.dice), find(ids.sides)];
    return base && dice && sides ? [{ label: nameOf(base.label), base, dice, sides }] : [];
  });
}

/** `Attack 1 - Damage Base` is the base of `Attack 1 - Damage`. */
function nameOf(base: string): string {
  return base.replace(/\s*-?\s*base$/i, "") || base;
}

/** The lowest and the highest that can be rolled. */
export type Range = { min: number; max: number };

const whole = (value: string) => Number.parseInt(value, 10) || 0;

/** What a total rolls: each die at least 1 and at most its sides. No dice, or dice without sides, add nothing to the base. */
export function rangeOf({ base, dice, sides }: Total, read = (field: FieldView) => field.value) {
  return rolled(whole(read(base)), whole(read(dice)), whole(read(sides)));
}

function rolled(base: number, dice: number, sides: number): Range {
  if (dice <= 0 || sides <= 0) return { min: base, max: base };
  return { min: base + dice, max: base + dice * sides };
}

/** A range as the game writes it, `12 - 13`, or as one number. */
export function rangeText({ min, max }: Range): string {
  return min === max ? String(min) : `${min} - ${max}`;
}

/** A range as it is typed: `12 - 13`, `12-13`, `12 to 13` or one number. Null for anything else, or one that runs backwards. */
export function parseRange(text: string): Range | null {
  const [, low, high = low] =
    /^([+-]?\d+)(?:\s*(?:-|–|—|to)\s*([+-]?\d+))?$/i.exec(text.trim()) ?? [];
  if (low === undefined || high === undefined) return null;
  const range = { min: Number(low), max: Number(high) };
  return range.min <= range.max ? range : null;
}

/**
 * The values that make a total roll a range, of the fields that have others: none when it rolls it already. It keeps its number
 * of dice where they can roll the range, and else takes the most that can. As each die gives at least 1, there are no more than
 * leave the base at 0, World Editor's least.
 * @param older Whether other values are on their way to the fields: then it gives all three, also those that they have now.
 */
export function valuesFor(
  total: Total,
  range: Range,
  older = false,
): { field: FieldView; value: string }[] {
  const now = rangeOf(total);
  const rollsIt = now.min === range.min && now.max === range.max;
  if (rollsIt && !older) return [];
  const dicesNow = whole(total.dice.value);
  const { base, dice, sides } = rollsIt
    ? { base: whole(total.base.value), dice: dicesNow, sides: whole(total.sides.value) }
    : solved(range, dicesNow);
  return [
    { field: total.base, value: String(base) },
    { field: total.dice, value: String(dice) },
    { field: total.sides, value: String(sides) },
  ].filter(({ field, value }) => older || field.value.trim() !== value);
}

function solved({ min, max }: Range, dice: number) {
  const kept = Math.max(1, dice);
  const spread = max - min;
  if (spread === 0) {
    return min < kept
      ? { base: min, dice: 0, sides: 0 }
      : { base: min - kept, dice: kept, sides: 1 };
  }
  // A range from 0 or less has a base below 0 with any dice.
  let count = Math.min(kept, spread, min > 0 ? min : kept);
  while (spread % count !== 0) count--;
  return { base: min - count, dice: count, sides: spread / count + 1 };
}
