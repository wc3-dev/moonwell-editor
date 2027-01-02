import { describe, expect, it } from "vitest";
import type { PieceMap } from "../../bridge/index.ts";
import {
  added,
  allOf,
  areaOf,
  cropped,
  mirrored,
  moved,
  openId,
  type Piece,
  partOf,
  sizeOf,
  turned,
  wholeOf,
  withPart,
} from "./pieces.ts";
import { aMap } from "./testing.ts";

const area = (left: number, bottom: number, right: number, top: number) => ({
  left,
  bottom,
  right,
  top,
});
/** 64 by 32 tiles, of which 52 by 20 are played on. */
const wide = aMap("Wide.w3x", 64, 32);
const piece = (map: PieceMap = wide, more: Partial<Piece> = {}): Piece => ({
  ...added([], map, 1),
  ...more,
});

describe("a piece", () => {
  it("lies where its part begins, with the rest of its map around it", () => {
    const one = piece(wide, { left: 10, bottom: 20 });
    expect(areaOf(one)).toEqual(area(10, 20, 62, 40));
    expect(wholeOf(one)).toEqual(area(4, 16, 68, 48));
  });

  // The core's SmallCompositeMapTests has the same ways, with the corner that is this tile's lower left one in its map.
  it.each([
    [0, false, [3, 5]],
    [1, false, [46, 3]],
    [2, false, [48, 46]],
    [3, false, [5, 48]],
    [0, true, [48, 5]],
    [1, true, [46, 48]],
  ])(
    "shows a tile where the core puts it, with %i turns, mirrored: %s",
    (turns, mirrored, place) => {
      const map = aMap("Square.w3x", 64, 64);
      const { left, bottom } = map.playable;
      const placeOf = (part: Piece["part"]) => {
        const one = piece(map, { part, turns, mirrored });
        return [areaOf(one).left - wholeOf(one).left, areaOf(one).bottom - wholeOf(one).bottom];
      };
      const [x = 0, y = 0] = placeOf(map.playable);
      const [tileX = 0, tileY = 0] = placeOf(area(left + 3, bottom + 5, left + 4, bottom + 6));
      expect([tileX - x, tileY - y]).toEqual(place);
    },
  );

  it("turns and mirrors with its map, and is the same after four turns or two mirrors", () => {
    const one = piece();
    const left = turned(one, 1);
    // What was at the right is at the top, so the bottom's margin of 4 is at the right.
    expect(areaOf(left)).toEqual(area(16, -16, 36, 36));
    expect(wholeOf(left)).toEqual(area(8, -22, 40, 42));
    expect(turned(left, -1)).toEqual(one);
    expect([1, 2, 3, 4].reduce((at) => turned(at, 1), one)).toEqual(one);

    for (const at of [one, left, turned(left, 1), turned(one, -1)]) {
      const [before, after] = [wholeOf(at), wholeOf(mirrored(at))];
      const own = areaOf(at);
      expect(areaOf(mirrored(at))).toEqual(own);
      // As much of the map is to the left now as was to the right.
      expect(own.left - after.left).toBe(before.right - own.right);
      expect(own.bottom - after.bottom).toBe(own.bottom - before.bottom);
      expect(mirrored(mirrored(at))).toEqual(at);
    }
  });

  it("shows another part of its map without moving it", () => {
    for (const at of [piece(), turned(piece(), 1), mirrored(turned(piece(), -1))]) {
      const whole = withPart(at, allOf(wide));
      expect(areaOf(whole)).toEqual(wholeOf(at));
      expect([partOf(at), partOf(whole)]).toEqual(["playable", "whole"]);
      expect(withPart(whole, wide.playable)).toEqual(at);
    }
  });

  it("is cropped by the edge that is dragged, however it is turned, and not beyond its map", () => {
    for (const at of [piece(), turned(piece(), 1), mirrored(turned(piece(), -1))]) {
      const before = areaOf(at);
      const whole = wholeOf(at);
      const less = cropped(at, { x: -1, y: 0 }, { x: 5, y: 3 });
      expect(areaOf(less)).toEqual({ ...before, left: before.left + 5 });
      expect(wholeOf(less)).toEqual(whole);
      expect(partOf(less)).toBeNull();
      expect(areaOf(cropped(at, { x: 1, y: 1 }, { x: 999, y: 999 }))).toEqual({
        ...before,
        right: whole.right,
        top: whole.top,
      });
      const least = areaOf(cropped(at, { x: 1, y: 0 }, { x: -999, y: 0 }));
      expect(least.right - least.left).toBe(1);
    }
  });

  it("goes to the edges of others that are near", () => {
    const other = piece(wide, { id: 2, left: 100, bottom: 0 });
    const at = moved(piece(), { x: 45.4, y: 1.2 }, [other], 4);
    expect([at.left, at.bottom]).toEqual([48, 0]);
    const free = moved(piece(), { x: 40.4, y: 7.6 }, [other], 4);
    expect([free.left, free.bottom]).toEqual([40, 8]);
    const crop = cropped(piece(wide, { left: 50 }), { x: 1, y: 0 }, { x: -3, y: 0 }, [other], 4);
    expect(areaOf(crop).right).toBe(100);
  });
});

describe("the maps that are added", () => {
  it("come beside each other, as near to a square as they can be", () => {
    const square = aMap("Square.w3x", 64, 64);
    const all: Piece[] = [];
    for (let id = 1; id <= 4; id++) all.push(added(all, square, id));
    expect(all.map(({ left, bottom }) => [left, bottom])).toEqual([
      [0, 0],
      [52, 0],
      [0, 52],
      [52, 52],
    ]);
  });

  it("leave the open map its size when it has room, and all that is around its playable area", () => {
    const map = aMap("Mine.w3x", 100, 64, {
      playable: { left: 20, bottom: 10, right: 80, top: 50 },
    });
    const open: Piece = { ...added([], map, openId), left: 5, bottom: 5 };
    expect(sizeOf([open])).toMatchObject({ width: 100, height: 64 });
    // The other takes what is there on the right, and the margins on the left and below stay.
    const beside = { ...added([], aMap("Other.w3x", 64, 64), 1), left: 65, bottom: 5 };
    expect(sizeOf([open, beside])).toMatchObject({
      ...{ width: 160, height: 96, playable: { width: 112, height: 52 } },
      most: { width: 480 - 20 - 6, height: 480 - 10 - 8 },
    });
  });

  it("make a map that has room for them and for the edge around", () => {
    expect(sizeOf([])).toBeNull();
    expect(sizeOf([piece()])).toEqual({
      width: 64,
      height: 32,
      playable: { width: 52, height: 20 },
      most: { width: 468, height: 468 },
      tooLarge: false,
      tooSmall: false,
    });
    const far = piece(wide, { id: 2, left: 417 });
    expect(sizeOf([piece(), far])).toMatchObject({ width: 512, tooLarge: true });
    expect(sizeOf([piece(), { ...far, left: 416 }])).toMatchObject({ width: 480, tooLarge: false });
    expect(sizeOf([cropped(piece(), { x: 0, y: 1 }, { x: 0, y: -5 })])?.tooSmall).toBe(true);
  });
});
