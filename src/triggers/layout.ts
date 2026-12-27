/** A category's grid: where its cards go, and where the view goes over them. Svelte Flow pans, zooms and drags. */
import type { CardMove } from "../bridge/index.ts";

/** The width of a card on the grid. */
export const cardWidth = 340;

/** The spacing of the grid's lines, which a card snaps to. */
export const grid = 20;

const titleHeight = 28;
const pitch = cardWidth + grid * 2;
const cardGap = grid;
const maxColumns = 16;

/** How far the view zooms out and in. */
export const minZoom = 0.1;
export const maxZoom = 1.5;

/** The smallest a category opens at: one long trigger should not shrink the rest to slivers. */
export const openZoom = 1 / 3;

/** Below this a card's text cannot be read, and it shows its name large instead. */
export const farZoom = 0.45;

/** What the view shows: the grid's origin on screen, and its zoom, as Svelte Flow's viewport. */
export type View = { x: number; y: number; zoom: number };

/** A card on the grid. */
export type Box = { id: number; x: number; y: number; width: number; height: number };

/** A card to place: where it was put, if it ever was, and how tall it is drawn. */
export type CardSize = { id: number; place: { x: number; y: number } | null; height: number };

/** The column of each card that was never put anywhere, by its id. */
export type KeptColumns = ReadonlyMap<number, number>;

/** How many columns cards of these heights stand in to fill a screen of this width over height. */
export function columnsFor(heights: number[], aspect: number): number {
  const total = heights.reduce((sum, height) => sum + height + cardGap, 0);
  const columns = Math.round(Math.sqrt((aspect * total) / pitch));
  return Number.isNaN(columns) ? 1 : Math.max(1, Math.min(maxColumns, columns));
}

/**
 * Every card's box. A card with a place stays there; the others go in columns, below what stands there: each in the one that is
 * kept for it, or else in the shortest.
 */
export function laidOut(cards: CardSize[], columns: number, kept: KeptColumns = new Map()): Box[] {
  const bottoms = new Array<number>(columns).fill(0);
  for (const card of cards) {
    if (!card.place) continue;
    const { x, y } = card.place;
    // It can stand in two columns.
    for (let column = 0; column < columns; column++) {
      if (Math.abs(x - column * pitch) >= cardWidth + cardGap) continue;
      bottoms[column] = Math.max(bottoms[column] ?? 0, y + card.height + cardGap);
    }
  }

  return cards.map((card) => {
    if (card.place) return { id: card.id, ...card.place, width: cardWidth, height: card.height };
    const column = kept.get(card.id) ?? bottoms.indexOf(Math.min(...bottoms));
    const y = Math.ceil((bottoms[column] ?? 0) / grid) * grid;
    bottoms[column] = y + card.height + cardGap;
    return { id: card.id, x: column * pitch, y, width: cardWidth, height: card.height };
  });
}

/** The columns to keep once the cards stand in them, so that one that grows moves no other to another column. */
export function columnsToKeep(cards: CardSize[], boxes: Box[], kept: KeptColumns): KeptColumns {
  const columnOf = ({ id, place }: CardSize, at: number) =>
    kept.get(id) ?? (place ? undefined : Math.round((boxes[at]?.x ?? 0) / pitch));
  return new Map(
    cards.flatMap((card, at) => {
      const column = columnOf(card, at);
      return column === undefined ? [] : [[card.id, column] as const];
    }),
  );
}

/**
 * The places to keep once a card was moved: all of the grid's, as a card that has none is placed by the others and
 * would otherwise jump.
 */
export function placesToSave(boxes: Box[], moved?: CardMove): CardMove[] {
  return boxes.map(({ id, x, y }) => (id === moved?.id ? moved : { id, x, y }));
}

/** The view that shows every card; never larger than life, nor smaller than `least`. */
export function fitted(boxes: Box[], width: number, height: number, least = minZoom): View {
  if (boxes.length === 0) return { x: grid, y: grid, zoom: 1 };
  const left = Math.min(...boxes.map((box) => box.x));
  const top = Math.min(...boxes.map((box) => box.y));
  const right = Math.max(...boxes.map((box) => box.x + box.width));
  const bottom = Math.max(...boxes.map((box) => box.y + box.height));
  const margin = grid;
  const zoom = Math.max(
    least,
    Math.min(1, (width - margin * 2) / (right - left), (height - margin * 2) / (bottom - top)),
  );
  return { x: margin - left * zoom, y: margin - top * zoom, zoom };
}

/** True when a card's title bar is wholly on screen. */
export function titleInView(box: Box, view: View, width: number, height: number): boolean {
  const left = view.x + box.x * view.zoom;
  const top = view.y + box.y * view.zoom;
  return (
    left >= 0 &&
    left + box.width * view.zoom <= width &&
    top >= 0 &&
    top + titleHeight * view.zoom <= height
  );
}

/** The view that brings a card to the top middle of the screen. */
export function focused(box: Box, width: number, zoom: number): View {
  return { x: width / 2 - (box.x + box.width / 2) * zoom, y: grid - box.y * zoom, zoom };
}
