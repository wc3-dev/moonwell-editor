/**
 * Where the maps lie that are pieced together, in tiles on a plane that they share, with north up. All here is worked out without the
 * page. The core turns and mirrors a piece in the same way (`PlacedPiece`).
 */
import {
  type CornerArea,
  type MapPiece,
  newMapRules,
  type PieceMap,
  toolRules,
} from "../../bridge/index.ts";

/** A map that is laid out, or a part of one. */
export type Piece = Readonly<Required<Omit<MapPiece, "path">>> & {
  readonly id: number;
  readonly map: PieceMap;
};

/** The number of the open map as a piece, when others are added to that. It is the first of them: all others lie over it. */
export const openId = 0;

export const isOpen = ({ id }: Piece): boolean => id === openId;

/** An edge or a corner of a piece: which side of it to the right (1) or left (-1), and up (1) or down (-1). 0 is neither. */
export type Grip = { readonly x: -1 | 0 | 1; readonly y: -1 | 0 | 1 };

type Move = { x: number; y: number };
/** So many tiles before something and after it. */
type Sides = [before: number, after: number];

export const wideOf = ({ left, right }: CornerArea): number => right - left;
export const highOf = ({ bottom, top }: CornerArea): number => top - bottom;

const shifted = ({ left, bottom, right, top }: CornerArea, x: number, y: number): CornerArea => ({
  left: left + x,
  bottom: bottom + y,
  right: right + x,
  top: top + y,
});

const isSame = (one: CornerArea, other: CornerArea): boolean =>
  one.left === other.left &&
  one.bottom === other.bottom &&
  one.right === other.right &&
  one.top === other.top;

/** All of a map, by its own corners. */
export const allOf = ({ width, height }: PieceMap): CornerArea => ({
  left: 0,
  bottom: 0,
  right: width,
  top: height,
});

/** A part of a piece's map as it lies once the map is mirrored and turned, from the lower left corner that the map has then. */
function laid({ map, turns, mirrored }: Piece, part: CornerArea): CornerArea {
  let { width, height } = map;
  let at = mirrored ? { ...part, left: width - part.right, right: width - part.left } : part;
  for (let turn = 0; turn < turns; turn++) {
    at = { left: height - at.top, bottom: at.left, right: height - at.bottom, top: at.right };
    [width, height] = [height, width];
  }
  return at;
}

/** What `laid` makes such an area of: the part of the map, by its own corners. */
function unlaid({ map, turns, mirrored }: Piece, area: CornerArea): CornerArea {
  let [width, height] = turns % 2 === 0 ? [map.width, map.height] : [map.height, map.width];
  let at = area;
  for (let turn = 0; turn < turns; turn++) {
    at = { left: at.bottom, bottom: width - at.right, right: at.top, top: width - at.left };
    [width, height] = [height, width];
  }
  return mirrored ? { ...at, left: width - at.right, right: width - at.left } : at;
}

/** Where a piece lies. */
export function areaOf(piece: Piece): CornerArea {
  const at = laid(piece, piece.part);
  return shifted(at, piece.left - at.left, piece.bottom - at.bottom);
}

/** Where all of the map would lie that a piece is a part of. */
export function wholeOf(piece: Piece): CornerArea {
  const at = laid(piece, piece.part);
  return shifted(laid(piece, allOf(piece.map)), piece.left - at.left, piece.bottom - at.bottom);
}

/** The area around some pieces; null for none. */
export function around(pieces: readonly Piece[]): CornerArea | null {
  const areas = pieces.map(areaOf);
  if (areas.length === 0) return null;
  return {
    left: Math.min(...areas.map(({ left }) => left)),
    bottom: Math.min(...areas.map(({ bottom }) => bottom)),
    right: Math.max(...areas.map(({ right }) => right)),
    top: Math.max(...areas.map(({ top }) => top)),
  };
}

/** The piece with another part of its map, which stays where it is. */
export function withPart(piece: Piece, part: CornerArea): Piece {
  const whole = wholeOf(piece);
  const { left, bottom } = laid(piece, part);
  return { ...piece, part, left: whole.left + left, bottom: whole.bottom + bottom };
}

/** Which part a piece is of its map: its playable area, all of it, or another one. A map can have both the same. */
export function partOf({ map, part }: Piece): "playable" | "whole" | null {
  if (isSame(part, map.playable)) return "playable";
  return isSame(part, allOf(map)) ? "whole" : null;
}

/** The piece turned by quarters counter-clockwise, about its middle. */
export function turned(piece: Piece, quarters: 1 | -1): Piece {
  const { left, bottom, right, top } = areaOf(piece);
  const aside = Math.trunc((right - left - (top - bottom)) / 2);
  return {
    ...piece,
    turns: (piece.turns + quarters + 4) % 4,
    left: left + aside,
    bottom: bottom - aside,
  };
}

/** The piece with left and right in each other's place, as it shows. The core mirrors a map before it turns it. */
export const mirrored = (piece: Piece): Piece => ({
  ...piece,
  turns: (4 - piece.turns) % 4,
  mirrored: !piece.mirrored,
});

/** How far to go for one of some edges to be on one of the lines; 0 when none is near. */
function toLine(edges: number[], lines: number[], reach: number): number {
  let nearest = 0;
  let away = reach;
  for (const edge of edges) {
    for (const line of lines) {
      const distance = Math.abs(line - edge);
      if (distance <= away) {
        away = distance;
        nearest = line - edge;
      }
    }
  }
  return nearest;
}

const across = (pieces: readonly Piece[]) =>
  pieces.map(areaOf).flatMap(({ left, right }) => [left, right]);
const up = (pieces: readonly Piece[]) =>
  pieces.map(areaOf).flatMap(({ bottom, top }) => [bottom, top]);

/**
 * The piece moved.
 * @param by How many tiles.
 * @param others The pieces whose edges its own go to.
 * @param reach From how many tiles away they do.
 */
export function moved(piece: Piece, by: Move, others: readonly Piece[] = [], reach = 0): Piece {
  const { left, bottom, right, top } = shifted(areaOf(piece), by.x, by.y);
  return {
    ...piece,
    left: Math.round(left + toLine([left, right], across(others), reach)),
    bottom: Math.round(bottom + toLine([bottom, top], up(others), reach)),
  };
}

/** The piece with an edge or a corner moved, which shows more of its map or less. Its other edges stay, at least a tile away. */
export function cropped(
  piece: Piece,
  grip: Grip,
  by: Move,
  others: readonly Piece[] = [],
  reach = 0,
): Piece {
  const area = areaOf(piece);
  const whole = wholeOf(piece);
  const edge = (at: number, lines: number[], least: number, most: number) =>
    Math.min(Math.max(Math.round(at + toLine([at], lines, reach)), least), most);
  const [x, y] = [across(others), up(others)];
  if (grip.x < 0) area.left = edge(area.left + by.x, x, whole.left, area.right - 1);
  if (grip.x > 0) area.right = edge(area.right + by.x, x, area.left + 1, whole.right);
  if (grip.y < 0) area.bottom = edge(area.bottom + by.y, y, whole.bottom, area.top - 1);
  if (grip.y > 0) area.top = edge(area.top + by.y, y, area.bottom + 1, whole.top);
  return withPart(piece, unlaid(piece, shifted(area, -whole.left, -whole.bottom)));
}

/** A new piece of a map's playable area, beside the others where all of them together are the smallest and nearest to a square. */
export function added(pieces: readonly Piece[], map: PieceMap, id: number): Piece {
  const piece: Piece = {
    id,
    map,
    part: map.playable,
    left: 0,
    bottom: 0,
    turns: 0,
    mirrored: false,
    levels: 0,
    imports: true,
  };
  return beside(pieces, piece);
}

/** A piece where it is on no other one, and all are the smallest and nearest to a square. */
export function beside(pieces: readonly Piece[], piece: Piece): Piece {
  const areas = pieces.map(areaOf);
  const isFree = (area: CornerArea) =>
    areas.every(
      (other) =>
        area.left >= other.right ||
        area.right <= other.left ||
        area.bottom >= other.top ||
        area.top <= other.bottom,
    );
  const spots = areas.flatMap(({ left, bottom, right, top }) => [
    { left: right, bottom },
    { left, bottom: top },
  ]);
  const worth = (at: Piece): number => {
    const all = around([...pieces, at]) as CornerArea;
    return Math.max(wideOf(all), highOf(all)) * 1e4 + wideOf(all) + highOf(all);
  };
  return (
    spots
      .map((spot) => ({ ...piece, ...spot }))
      .filter((at) => isFree(areaOf(at)))
      .reduce<Piece | null>((best, at) => (best && worth(best) <= worth(at) ? best : at), null) ??
    piece
  );
}

const { marginLeft, marginRight, marginBottom, marginTop } = newMapRules;
const { leastSize, mostSize, sizeStep, leastPlayable } = toolRules;

/**
 * The size of the map that some pieces make, and what is played on: the area around them. Null without a piece. The open map keeps what
 * it has around its playable area, and its size when that is enough (`PieceLayout`).
 */
export function sizeOf(pieces: readonly Piece[]) {
  const all = around(pieces);
  if (!all) return null;
  const open = pieces.find(isOpen);
  const stays = open && wholeOf(open);
  const playable = { width: wideOf(all), height: highOf(all) };
  /** How many tiles there are along a side, and the most of them that can be played on. */
  const fitted = (tiles: number, [before, after]: Sides, kept: Sides) => {
    const [first, last] = [Math.max(before, kept[0]), Math.max(after, kept[1])];
    const all = tiles + first + last;
    const size =
      first === kept[0] && last === kept[1]
        ? all
        : Math.max(Math.ceil(all / sizeStep) * sizeStep, leastSize);
    return { size, most: mostSize - first - last };
  };
  const across = fitted(
    playable.width,
    [marginLeft, marginRight],
    stays ? [all.left - stays.left, stays.right - all.right] : [0, 0],
  );
  const up = fitted(
    playable.height,
    [marginBottom, marginTop],
    stays ? [all.bottom - stays.bottom, stays.top - all.top] : [0, 0],
  );
  return {
    width: across.size,
    height: up.size,
    playable,
    most: { width: across.most, height: up.most },
    tooLarge: across.size > mostSize || up.size > mostSize,
    tooSmall: Math.min(playable.width, playable.height) < leastPlayable,
  };
}

/** A piece as the core takes it. */
export const sent = ({
  map,
  part,
  left,
  bottom,
  turns,
  mirrored,
  levels,
  imports,
}: Piece): MapPiece => ({
  path: map.path,
  part,
  left,
  bottom,
  turns,
  mirrored,
  levels,
  imports,
});
