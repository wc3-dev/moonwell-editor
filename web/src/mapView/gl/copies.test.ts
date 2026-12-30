import { mat4 } from "gl-matrix";
import { describe, expect, it, vi } from "vitest";
import { instanceFloats } from "./batches.ts";
import { CopyList, CopySheet } from "./copies.ts";
import { anyGl, type FakeFloats, type FakeTexture, fakeGl } from "./testing.ts";

vi.mock("./program.ts", async () => (await import("./testing.ts")).floatTextures);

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

  it("gives a room that was given back to a batch of about as many copies", () => {
    const list = new CopyList(fakeGl());
    const rooms = [100, 100].map((count) => list.room(count));
    const [first, second] = rooms;
    if (!first || !second) throw new Error("no rooms");
    list.giveBack(first);
    expect(list.room(129).first).not.toBe(first.first);
    const again = list.room(120);
    expect([again.first, again.kept.length, again.count]).toEqual([first.first, 120, 0]);
    expect(list.room(120).first).not.toBe(first.first);
  });

  it("gives a batch with more copies than a page has room for one of its own", () => {
    const list = new CopyList(fakeGl());
    const few = list.room(10);
    const many = list.room(100000);
    expect(many.page).not.toBe(few.page);
    expect(many.kept.length).toBe(100000);
  });
});

describe("CopySheet", () => {
  /** Copies at 1, 2, 3 and so on along x, each numbered as it is; one with the number 0 is a hole. */
  const line = (...numbers: number[]) => {
    const instances = new Float32Array(numbers.length * instanceFloats);
    numbers.forEach((number, copy) => {
      const at = copy * instanceFloats;
      instances.set(mat4.fromTranslation(mat4.create(), [number, 20, 30]), at);
      instances.set([0.1, 0.2, 0.3, 0.4, 0.5, 0.6, number], at + 16);
      if (number === 0) instances.fill(Number.NaN, at, at + instanceFloats);
    });
    return { instances, count: numbers.length };
  };
  const upTo = (count: number) => Array.from({ length: count }, (_, copy) => copy + 1);
  const textureOf = ({ texture }: CopySheet) => texture as unknown as FakeFloats;
  const copyAt = (sheet: CopySheet, x: number, row: number) => {
    const { width, texels } = textureOf(sheet);
    const at = (row * width + x * 5) * 4;
    return [...texels.subarray(at, at + 20)].map((part) => Math.round(part * 10) / 10);
  };

  it("has the rows of a copy's matrix, its tint and number, and its team", () => {
    expect(copyAt(new CopySheet(anyGl().gl, line(1, 2)), 1, 0)).toEqual([
      ...[1, 0, 0, 2],
      ...[0, 1, 0, 20],
      ...[0, 0, 1, 30],
      ...[0.1, 0.2, 0.3, 2],
      ...[0.4, 0.5, 0.6, 0],
    ]);
  });

  it("goes on in the next row", () => {
    const sheet = new CopySheet(anyGl().gl, line(...upTo(300)));
    expect(textureOf(sheet)).toMatchObject({ width: 256 * 5, height: 2 });
    expect(copyAt(sheet, 0, 1)[15]).toBe(257);
  });

  it("writes only the rows with copies that an edit has changed", () => {
    const { gl, deleted } = anyGl();
    const numbers = [0, ...upTo(999)];
    const sheet = new CopySheet(gl, line(...numbers));
    const { texture } = sheet;
    sheet.take(line(...numbers));
    expect(textureOf(sheet).written).toEqual([]);
    sheet.take(line(...numbers.with(300, 7).with(600, 8)));
    expect(textureOf(sheet).written).toEqual([{ from: 1, to: 2 }]);
    expect(copyAt(sheet, 600 - 512, 2)[3]).toBe(8);
    // It has room for some more in its last row.
    sheet.take(line(...upTo(1001)));
    expect([sheet.texture, deleted]).toEqual([texture, []]);
    sheet.take(line(...upTo(1025)));
    expect(deleted).toEqual([texture]);
    expect(copyAt(sheet, 0, 4)[15]).toBe(1025);
  });
});
