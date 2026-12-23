import type { FieldView } from "../bridge/index.ts";
import { graphics, t } from "../controls/index.ts";

/** One category of an object's fields. */
export type Category = {
  /** Its name in the game's data (`stats`). */
  key: string;
  /** Its name to show (`Stats`). */
  name: string;
  fields: FieldView[];
};

/** The categories in the order they show; any other comes after these, by name. */
const known: Record<string, string> = {
  stats: t("category.stats"),
  combat: t("category.combat"),
  abil: t("category.abil"),
  art: t("category.art"),
  move: t("category.move"),
  path: t("category.path"),
  sound: t("category.sound"),
  tech: t("category.tech"),
  text: t("category.text"),
  editor: t("category.editor"),
  data: t("category.data"),
};
const order = Object.keys(known);

function nameOf(key: string): string {
  if (key === "") return t("category.none");
  return known[key] ?? key.charAt(0).toUpperCase() + key.slice(1);
}

/** The fields by category, each category's by their sort key, as World Editor has them: a field without one is last. */
export function categoriesOf(fields: FieldView[]): Category[] {
  const byKey = Map.groupBy(fields, (field) => field.category);
  return [...byKey]
    .map(([key, fields]) => ({ key, name: nameOf(key), fields: fields.toSorted(bySortKey) }))
    .toSorted((a, b) => rank(a.key) - rank(b.key) || compare(a.key, b.key));
}

function bySortKey(a: FieldView, b: FieldView): number {
  return Number(a.sort === "") - Number(b.sort === "") || compare(a.sort, b.sort);
}

function rank(key: string): number {
  const at = order.indexOf(key);
  return at < 0 ? order.length : at;
}

function compare(a: string, b: string): number {
  return a < b ? -1 : a > b ? 1 : 0;
}

/** A field as the graphics mode shows it: some standard values, such as the Priest's icon, are the mode's own. */
export function inMode(field: FieldView): FieldView {
  const own = field.modes?.[graphics.mode];
  if (own === undefined) return field;
  return field.changed ? { ...field, base: own } : { ...field, value: own, base: own };
}
