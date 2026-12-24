import { expect, it } from "vitest";
import { boundsOf, sizeAfter } from "./bounds.ts";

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
