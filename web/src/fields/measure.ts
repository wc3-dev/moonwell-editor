import { fieldsOf, isTotal, type Row } from "./rows.ts";
import type { Editor, FieldValues } from "./values.ts";

/** The narrowest and the widest the names' column may be, in pixels. */
const least = 140;
const most = 420;
/** The space in a name's cell beside its text, before its id, and before the name of one of a total's dice. */
const padding = 16;
const beforeId = 6;
const inset = 20;
/** The space beside a name in the table of the levels: the cell's own, its lines, and the mark of a changed field. */
const inTable = 30;
/** How wide a cell of that table is: at least, and with a value of each kind that is no number. A box scrolls a longer one. */
const leastInTable = 72;
const inCell: Record<Exclude<Editor, "number">, number> = {
  switch: 72,
  choice: 150,
  flags: 224,
  objects: 200,
  color: 140,
  table: 224,
  text: 224,
};
/** How wide a digit is, the space beside a number, and what puts a changed one back. */
const digit = 7;
const besideNumber = 28;
const reset = 18;

let context: CanvasRenderingContext2D | null | undefined;

function widthOf(text: string, font: string): number {
  context ??= document.createElement("canvas").getContext("2d");
  if (!context) return 0;
  context.font = font;
  return context.measureText(text).width;
}

/** Measures names, each with its id after it when `ids` is true. */
function names(ids: boolean): (name: string, id: string) => number {
  const fonts = getComputedStyle(document.documentElement);
  const [ui, mono] = ["--font-ui", "--font-mono"].map((name) => fonts.getPropertyValue(name));
  return (name, id) =>
    widthOf(name, `12px ${ui || "sans-serif"}`) +
    (ids && id ? beforeId + widthOf(id, `11.5px ${mono || "monospace"}`) : 0);
}

/** How wide the column of the names is in a table of fields with levels. */
export function levelNamesWidth(rows: Row[], ids: boolean): number {
  const width = names(ids);
  return Math.ceil(Math.max(...rows.map(({ label, id }) => width(label, id)))) + inTable;
}

/** How wide the column of each level is in that table, by what is in it: about as the browser would make it. */
export function levelWidths(
  rows: Row[],
  levels: number,
  values: Pick<FieldValues, "editorOf" | "textOf">,
): number[] {
  const widths = Array.from({ length: levels }, () => leastInTable);
  for (const { items } of rows) {
    const [first] = items;
    if (!first || isTotal(first)) continue;
    const editor = values.editorOf(first);
    for (const [at, field] of items.entries()) {
      if (isTotal(field) || field.value === "") continue;
      const width =
        editor === "number" ? values.textOf(field).length * digit + besideNumber : inCell[editor];
      widths[at] = Math.max(widths[at] ?? 0, width + (field.changed ? reset : 0));
    }
  }
  return widths;
}

/**
 * How wide the names of some rows are, with the ids after them when `ids` is true, so that the values start just past them
 * (mdlsvensson, 2026-10-27). The names of the fields with levels are in their table.
 */
export function columnWidth(rows: Row[], ids: boolean): number {
  const width = names(ids);
  const widths = rows
    .filter((row) => !row.levels)
    .flatMap(({ items }) => items)
    .flatMap((item) =>
      isTotal(item)
        ? [
            width(item.label, ""),
            ...fieldsOf(item).map(({ label, id }) => inset + width(label, id)),
          ]
        : [width(item.label, item.id)],
    );
  return Math.round(Math.min(most, Math.max(least, ...widths.map((width) => width + padding))));
}
