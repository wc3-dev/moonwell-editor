import { fieldsOf, isTotal, type Row } from "./rows.ts";

/** The narrowest and the widest the names' column may be, in pixels. */
const least = 140;
const most = 420;
/** The space in a name's cell beside its text, before its id, and before the name of one of a total's dice. */
const padding = 16;
const beforeId = 6;
const inset = 20;

let context: CanvasRenderingContext2D | null | undefined;

function widthOf(text: string, font: string): number {
  context ??= document.createElement("canvas").getContext("2d");
  if (!context) return 0;
  context.font = font;
  return context.measureText(text).width;
}

/**
 * How wide the names of some rows are, with the ids after them when `ids` is true, so that the values start just past them
 * (mdlsvensson, 2026-10-27). The names of the fields with levels are in their table.
 */
export function columnWidth(rows: Row[], ids: boolean): number {
  const fonts = getComputedStyle(document.documentElement);
  const [ui, mono] = ["--font-ui", "--font-mono"].map((name) => fonts.getPropertyValue(name));
  const width = (name: string, id: string) =>
    widthOf(name, `12px ${ui || "sans-serif"}`) +
    (ids && id ? beforeId + widthOf(id, `11.5px ${mono || "monospace"}`) : 0);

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
