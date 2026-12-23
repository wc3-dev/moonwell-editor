import { mat4 } from "gl-matrix";
import { describe, expect, it } from "vitest";
import { instanceFloats } from "./batches.ts";
import { CopyList, copyTexelsOf } from "./copies.ts";
import { type FakeTexture, fakeGl } from "./testing.ts";

const kept = (...copies: number[]) => Uint32Array.from(copies);

/** The copies seen of a room on the card, and the writes to its page. */
function onCard({ page, first, count }: ReturnType<CopyList["room"]>) {
  const { numbers, writes } = page.texture as unknown as FakeTexture;
  return { copies: [...numbers.subarray(first, first + count)], writes: writes.length };
}

describe("CopyList", () => {
  it("writes what a view sees of many batches at once", () => {
    const list = new CopyList(fakeGl());
    const [trees, units] = [list.room(4), list.room(2)];
    list.fill(trees, kept(1, 3), 2);
    list.fill(units, kept(0, 1), 2);
    list.send();
    expect(onCard(trees)).toEqual({ copies: [1, 3], writes: 1 });
    expect(onCard(units)).toEqual({ copies: [0, 1], writes: 1 });
  });

  it("writes nothing while the same is seen", () => {
    const list = new CopyList(fakeGl());
    const trees = list.room(4);
    for (let frame = 0; frame < 3; frame++) {
      list.fill(trees, kept(1, 3), 2);
      list.send();
    }
    expect(onCard(trees).writes).toBe(1);
  });

  it("writes only the rows that something changed in", () => {
    const list = new CopyList(fakeGl());
    const all = Uint32Array.from({ length: 5000 }, (_, copy) => copy);
    const trees = list.room(all.length);
    list.fill(trees, all, all.length);
    list.send();
    list.fill(trees, all.subarray(1), 4000);
    list.fill(trees, all, 1500);
    list.send();
    expect((trees.page.texture as unknown as FakeTexture).writes).toEqual([5, 4]);
    list.fill(trees, all.subarray(1), 3);
    list.send();
    expect((trees.page.texture as unknown as FakeTexture).writes).toEqual([5, 4, 1]);
    expect(onCard(trees).copies).toEqual([1, 2, 3]);
  });

  it("gives a batch with more copies than a page has room for one of its own", () => {
    const list = new CopyList(fakeGl());
    const few = list.room(10);
    const many = list.room(100000);
    expect(many.page).not.toBe(few.page);
    expect(many.kept.length).toBe(100000);
  });
});

describe("copyTexelsOf", () => {
  /** Copies at 1, 2, 3 and so on along x, each numbered as it is. */
  const line = (count: number) => {
    const instances = new Float32Array(count * instanceFloats);
    for (let copy = 0; copy < count; copy++) {
      const at = copy * instanceFloats;
      instances.set(mat4.fromTranslation(mat4.create(), [copy + 1, 20, 30]), at);
      instances.set([0.1, 0.2, 0.3, 0.4, 0.5, 0.6, copy + 1], at + 16);
    }
    return { instances, count };
  };
  const copyAt = ({ width, texels }: ReturnType<typeof copyTexelsOf>, x: number, row: number) =>
    [...texels.subarray((row * width + x) * 4, (row * width + x) * 4 + 20)].map(
      (part) => Math.round(part * 10) / 10,
    );

  it("has the rows of a copy's matrix, its tint and number, and its team", () => {
    expect(copyAt(copyTexelsOf(line(2)), 5, 0)).toEqual([
      ...[1, 0, 0, 2],
      ...[0, 1, 0, 20],
      ...[0, 0, 1, 30],
      ...[0.1, 0.2, 0.3, 2],
      ...[0.4, 0.5, 0.6, 0],
    ]);
  });

  it("goes on in the next row", () => {
    const many = copyTexelsOf(line(300));
    expect([many.width, many.height]).toEqual([256 * 5, 2]);
    expect(copyAt(many, 0, 1)[15]).toBe(257);
  });
});
