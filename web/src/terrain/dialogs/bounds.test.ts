import { expect, it } from "vitest";
import { boundsOf, dragged, resized, sizeAfter } from "./bounds.ts";

/** 128 by 96 tiles around 0, 0, of which 6 at the sides, 4 below and 8 above are not played on. */
const map = {
  columns: 129,
  rows: 97,
  left: -8192,
  bottom: -6144,
  bounds: {
    playable: { left: -7424, bottom: -5632, right: 7424, top: 5120 },
    camera: { left: 0, bottom: 0, right: 0, top: 0 },
  },
};
const margins = { left: 6, bottom: 4, right: 6, top: 8 };

it("has the bounds of the map to begin with", () => {
  const nothing = { addLeft: 0, addBottom: 0, addRight: 0, addTop: 0 };
  expect(boundsOf(map)).toEqual({ ...nothing, ...margins });
  expect(boundsOf({ ...map, bounds: null })).toBeNull();
});

it("counts what is added, and what is left outside", () => {
  const added = { addLeft: 32, addBottom: 0, addRight: -64, addTop: 0 };
  expect(sizeAfter(map, { ...added, ...margins })).toEqual({
    across: 96,
    up: 96,
    playAcross: 84,
    playUp: 84,
  });
});

const added = (left: number, bottom: number, right: number, top: number) => ({
  addLeft: left,
  addBottom: bottom,
  addRight: right,
  addTop: top,
  ...margins,
});
const nothing = added(0, 0, 0, 0);

it("grows and shrinks where it is dragged, in steps", () => {
  expect(dragged(map, nothing, { x: 1, y: 0 }, { x: 20, y: 99 }, null)).toEqual(added(0, 0, 32, 0));
  expect(dragged(map, nothing, { x: 1, y: 0 }, { x: 15, y: 0 }, null)).toEqual(nothing);
  expect(dragged(map, nothing, { x: -1, y: 0 }, { x: 40, y: 0 }, null)).toEqual(
    added(-32, 0, 0, 0),
  );
  expect(dragged(map, nothing, { x: -1, y: -1 }, { x: -64, y: -32 }, null)).toEqual(
    added(64, 32, 0, 0),
  );
  // From what an edit made of it before.
  expect(dragged(map, added(32, 0, 0, 0), { x: 1, y: 1 }, { x: 0, y: 64 }, null)).toEqual(
    added(32, 0, 0, 64),
  );
});

it("keeps to the sizes that there are", () => {
  expect(dragged(map, nothing, { x: 1, y: 0 }, { x: 9999, y: 0 }, null)).toEqual(
    added(0, 0, 352, 0),
  );
  expect(dragged(map, nothing, { x: 0, y: 1 }, { x: 0, y: -9999 }, null)).toEqual(
    added(0, 0, 0, -64),
  );
  const locked = dragged(map, nothing, { x: 1, y: 1 }, { x: 9999, y: 9999 }, 4 / 3);
  expect(sizeAfter(map, locked)).toMatchObject({ across: 480, up: 352 });
  const least = dragged(map, nothing, { x: 1, y: 1 }, { x: -9999, y: -9999 }, 4 / 3);
  expect(sizeAfter(map, least)).toMatchObject({ across: 32, up: 32 });
});

it("keeps its ratio while that is locked, and the side across grows both ways", () => {
  // An edge: twice as wide, and twice as high about the middle.
  expect(dragged(map, nothing, { x: 1, y: 0 }, { x: 128, y: 0 }, 4 / 3)).toEqual(
    added(0, 48, 128, 48),
  );
  expect(dragged(map, nothing, { x: 0, y: -1 }, { x: 0, y: -96 }, 4 / 3)).toEqual(
    added(64, 96, 64, 0),
  );
  // A corner: the one across from it stays.
  expect(dragged(map, nothing, { x: -1, y: 1 }, { x: -128, y: 96 }, 4 / 3)).toEqual(
    added(128, 0, 0, 96),
  );
});

it("has the size that is typed, about its middle", () => {
  expect(resized(map, nothing, { across: 192, up: 96 }, null)).toEqual(added(32, 0, 32, 0));
  expect(resized(map, nothing, { across: 256, up: 96 }, 4 / 3)).toEqual(added(64, 48, 64, 48));
});

it("lets a map of an odd size keep it", () => {
  const odd = { columns: 101, rows: 101 };
  expect(resized(odd, nothing, { across: 99, up: 110 }, null)).toEqual(nothing);
  expect(sizeAfter(odd, resized(odd, nothing, { across: 120, up: 100 }, null))).toMatchObject({
    across: 128,
    up: 100,
  });
});
