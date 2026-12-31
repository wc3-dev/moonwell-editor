/** How an object's fields are laid out: in World Editor's categories and order, a row for each. */
import type { FieldView, ObjectView } from "../bridge/index.ts";
import { t } from "../controls/index.ts";
import { settings } from "../settings/index.ts";
import { rangeOf, rangeText, type Total, totalsOf } from "./dice.ts";

/** What can be selected, copied and put back: a field at one level, or a total of dice. */
export type Item = FieldView | Total;

export const isTotal = (item: Item): item is Total => "dice" in item;

/** The fields of an item. */
export const fieldsOf = (item: Item): FieldView[] =>
  isTotal(item) ? [item.base, item.dice, item.sides] : [item];

/** What tells an item from the others of its object. */
export const keyOf = (item: Item): string =>
  isTotal(item) ? `${item.base.id}:total` : `${item.id}:${item.level}`;

/** The id of the row it has: a total's is its base's. */
export const idOf = (item: Item): string => (isTotal(item) ? item.base.id : item.id);

/** The id it is a favourite by: one of a total's dice is a favourite with its total. */
export const favouriteIdOf = (item: Item, fields: readonly FieldView[]): string => {
  const id = idOf(item);
  const total = totalsOf(fields).find((total) => fieldsOf(total).some((part) => part.id === id));
  return total ? idOf(total) : id;
};

export const isChanged = (item: Item): boolean => fieldsOf(item).some((field) => field.changed);

export type Row = {
  id: string;
  label: string;
  /** What it shows, or for a field of each level the field at each, from level 1. */
  items: Item[];
  /** Whether it is a field of each level. */
  levels: boolean;
};

export type Category = {
  /** Its name in the game's data (`stats`). */
  key: string;
  name: string;
  rows: Row[];
};

/** The key of the category of the user's favourites, which the game's data has no category of. */
export const favouritesKey = "favourites";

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

/**
 * The fields by category, each category's by their sort key as World Editor has them: a field without one is last. A total of
 * dice is where the first of its fields would be.
 * @param asTheyCome Whether the categories stand in the order that the fields first have them, and by the names they have. Else they
 * are those of objects.
 */
export function categoriesOf(fields: FieldView[], asTheyCome = false): Category[] {
  const totals = new Map(
    totalsOf(fields).flatMap((total) => fieldsOf(total).map((field) => [field, total] as const)),
  );
  const byKey = Map.groupBy(fields, (field) => field.category);
  if (asTheyCome) {
    return [...byKey].map(([key, fields]) => ({ key, name: key, rows: rowsOf(fields, totals) }));
  }
  return [...byKey]
    .map(([key, fields]) => ({ key, name: nameOf(key), rows: rowsOf(fields, totals) }))
    .toSorted((a, b) => rank(a.key) - rank(b.key) || compare(a.key, b.key));
}

function rowsOf(fields: FieldView[], totals: Map<FieldView, Total>): Row[] {
  const rows = new Map<string, Row>();
  for (const field of fields.toSorted(bySortKey)) {
    const item = totals.get(field) ?? field;
    const id = idOf(item);
    const row = rows.get(id);
    if (!row) rows.set(id, { id, label: item.label, items: [item], levels: field.level > 0 });
    else if (row.levels) row.items.push(field);
  }
  return [...rows.values()].map((row) =>
    row.levels ? { ...row, items: row.items.toSorted(byLevel) } : row,
  );
}

const byLevel = (a: Item, b: Item) => (isTotal(a) || isTotal(b) ? 0 : a.level - b.level);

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

/** The rows as runs of fields with levels, which are one table, and of others. */
export function runsOf(rows: Row[]): Row[][] {
  const runs: Row[][] = [];
  for (const row of rows) {
    const last = runs.at(-1);
    if (last?.[0]?.levels === row.levels) last.push(row);
    else runs.push([row]);
  }
  return runs;
}

/** How many rows are made at once of a run that is longer than those of an object, and how long that is. */
const block = 40;
const most = 100;

/** The rows of a run in the blocks that they are made in: a long run takes too long to be made whole. */
export function blocksOf(rows: Row[]): Row[][] {
  if (rows.length <= most) return [rows];
  return Array.from({ length: Math.ceil(rows.length / block) }, (_, at) =>
    rows.slice(at * block, (at + 1) * block),
  );
}

/** The rows to keep of some categories, without the categories that are left with none. */
export function kept(categories: Category[], keep: (row: Row) => boolean): Category[] {
  return categories
    .map((category) => ({ ...category, rows: category.rows.filter(keep) }))
    .filter(({ rows }) => rows.length > 0);
}

/** Whether a row's name, id or a value of it holds a text, as the data has the value or as it shows. */
export function holds(row: Row, text: string, says: (field: FieldView) => string): boolean {
  const wanted = text.trim().toLowerCase();
  const has = (text: string) => text.toLowerCase().includes(wanted);
  return (
    has(row.label) ||
    row.items.some((item) => isTotal(item) && has(rangeText(rangeOf(item)))) ||
    row.items
      .flatMap(fieldsOf)
      .some((field) => has(field.label) || has(field.id) || has(field.value) || has(says(field)))
  );
}

/** The favourites of some categories as one of their own, in the order they stand in; null for none. */
export function favouritesOf(categories: Category[], ids: readonly string[]): Category | null {
  const rows = categories.flatMap(({ rows }) => rows).filter(({ id }) => ids.includes(id));
  return rows.length === 0 ? null : { key: favouritesKey, name: t("category.favourites"), rows };
}

/** How many fields some rows show; one of each level counts once. */
export function countOf(rows: Row[], counts: (field: FieldView) => boolean = () => true): number {
  const fields = rows.flatMap(({ items }) => items).flatMap(fieldsOf);
  return new Set(fields.filter(counts).map(({ id }) => id)).size;
}

/**
 * An object as the graphics mode shows it: some standard values, such as the Priest's icon, are the mode's own (mdlsvensson,
 * 2026-10-27).
 */
export function inMode(object: ObjectView): ObjectView {
  return { ...object, fields: object.fields.map(fieldInMode) };
}

function fieldInMode(field: FieldView): FieldView {
  const own = field.modes?.[settings.graphicsMode];
  if (!own) return field;
  const standard = { ...field, base: own.value, baseFileNames: own.fileNames };
  return field.changed ? standard : { ...standard, value: own.value, fileNames: own.fileNames };
}

/** The places of a button on the command card, which are set together. */
export type ButtonPlace = { x: FieldView; y: FieldView };

/** The fields of a button's place: a unit's, an ability's three, an upgrade's. Their labels are in the game's language. */
const buttonField = /^(ubp|abp|arp|aub|gbp)([xy])$/;

/** The button that a field is the X or the Y of (`Button Position - Normal (X)`); null for any other. */
export function buttonOf(field: FieldView, fields: FieldView[]): ButtonPlace | null {
  const [, name, axis] = buttonField.exec(field.id) ?? [];
  if (!name) return null;
  const find = (axis: string) =>
    fields.find(({ id, level }) => id === name + axis && level === field.level);
  const other = find(axis === "x" ? "y" : "x");
  if (!other) return null;
  return axis === "x" ? { x: field, y: other } : { x: other, y: field };
}

/** The extended tooltips, which have boxes of several lines (mdlsvensson, 2026-10-27). */
const extendedTooltips = new Set(["utub", "aub1", "auu1", "arut", "gub1", "fube"]);

/** Whether a field has a box of several lines from the start. */
export const hasLines = ({ id, meta }: FieldView): boolean =>
  extendedTooltips.has(id) || meta === "lines";
