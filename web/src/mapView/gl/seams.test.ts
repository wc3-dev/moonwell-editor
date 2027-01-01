import { describe, expect, it, vi } from "vitest";
import type { CliffPiece } from "../../bridge/index.ts";
import { runsOf } from "./runs.ts";
import { changedCorners, copiesNear, cornersOf, SeamlessNormals } from "./seams.ts";
import { anyGl, type FakeFloats } from "./testing.ts";

vi.mock("./program.ts", async () => (await import("./testing.ts")).floatTextures);

const piece = (column: number, row = 0, across = 1): CliffPiece => ({
  column,
  row,
  across,
  up: 1,
  model: "Cliff.mdx",
  cliffType: 0,
  baseZ: 0,
});

describe("where cliffs are lit another way", () => {
  it("is where some have gone or come", () => {
    const [one, two, three] = [piece(1), piece(5, 3, 2), piece(9)];
    expect(cornersOf([one, null, two])).toEqual({ left: 1, bottom: 0, right: 7, top: 4 });
    expect(changedCorners([one, two], [one, two])).toBeNull();
    expect(changedCorners([one, two], [one, null, three])).toEqual({
      left: 5,
      bottom: 0,
      right: 10,
      top: 4,
    });
  });

  it("has those on it or a corner beside it, and what meets these", () => {
    const area = { left: 10, bottom: 0, right: 12, top: 1 };
    const pieces = [5, 6, 7, 8, 11, 13, 14, 15, 16].map((column) => piece(column));
    const { own, beside } = copiesNear([null, ...pieces], area);
    const columns = (copies: number[]) => copies.map((copy) => pieces[copy - 1]?.column);
    expect(columns(own)).toEqual([8, 11, 13]);
    expect(columns(beside)).toEqual([6, 7, 14, 15]);
  });
});

describe("SeamlessNormals", () => {
  /** A list of `count` copies' normals, each all of one number. */
  const all = (size: number, ...values: number[]) =>
    Float32Array.from(values.flatMap((value) => Array<number>(size).fill(value)));

  it("writes the rows of the copies it takes, and is made anew only when there is no more room", () => {
    // Half a row of the texture each.
    const size = 1024 * 3;
    const { gl, deleted } = anyGl();
    const normals = new SeamlessNormals(gl, size);
    normals.take(8, [0, 1, 2, 3, 4, 5, 6, 7], all(size, 1, 2, 3, 4, 5, 6, 7, 8));
    const first = normals.texture as unknown as FakeFloats;
    expect([first.height, first.written]).toEqual([4, []]);
    normals.take(8, [6, 1], all(size, 60, 10));
    expect(first.written).toEqual([
      { from: 0, to: 0 },
      { from: 3, to: 3 },
    ]);
    const values = ({ texels }: FakeFloats) => [0, 1, 2, 6, 7].map((copy) => texels[copy * size]);
    expect(values(first)).toEqual([1, 10, 3, 60, 8]);

    normals.take(9, [8], all(size, 9));
    expect(deleted).toEqual([first]);
    const second = normals.texture as unknown as FakeFloats;
    expect(values(second)).toEqual([1, 10, 3, 60, 8]);
    normals.take(11, [10], all(size, 11));
    expect(normals.texture).toBe(second);
  });
});

it("counts numbers that follow one another as a run", () => {
  expect(runsOf([4, 2, 9, 3])).toEqual([
    { from: 2, to: 4 },
    { from: 9, to: 9 },
  ]);
});
