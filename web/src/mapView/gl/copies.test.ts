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
  /** A sheet with the copies of each of these, as it is on the card. */
  const sheetOf = (...batches: ReturnType<typeof line>[]) => {
    const { gl, deleted } = anyGl();
    const sheet = new CopySheet(gl);
    const places = batches.map((each) => sheet.give(each));
    sheet.send();
    return { sheet, deleted, places };
  };
  const upTo = (count: number) => Array.from({ length: count }, (_, copy) => copy + 1);
  const textureOf = ({ texture }: CopySheet) => texture as unknown as FakeFloats;
  /** The numbers of a copy by its place among all of the sheet's. */
  const copyAt = (sheet: CopySheet, copy: number) => {
    const { texels } = textureOf(sheet);
    const at = copy * 5 * 4;
    return [...texels.subarray(at, at + 20)].map((part) => Math.round(part * 10) / 10);
  };

  it("has the rows of a copy's matrix, its tint and number, and its team", () => {
    expect(copyAt(sheetOf(line(1, 2)).sheet, 1)).toEqual([
      ...[1, 0, 0, 2],
      ...[0, 1, 0, 20],
      ...[0, 0, 1, 30],
      ...[0.1, 0.2, 0.3, 2],
      ...[0.4, 0.5, 0.6, 0],
    ]);
  });

  it("has the copies of every batch in one texture, each where its place says", () => {
    const { sheet, places } = sheetOf(line(...upTo(300)), line(7), line(8, 9));
    expect(textureOf(sheet)).toMatchObject({ width: 256 * 5 });
    expect(copyAt(sheet, 256)[15]).toBe(257);
    expect(places.map(({ first }) => copyAt(sheet, first)[3])).toEqual([1, 7, 8]);
  });

  it("writes only the rows with copies that an edit has changed", () => {
    const numbers = [0, ...upTo(999)];
    const { sheet, deleted, places } = sheetOf(line(...numbers), line(5));
    const { texture } = sheet;
    const [before] = places;
    if (!before) throw new Error("no place");
    let place = sheet.take(before, line(...numbers));
    sheet.send();
    expect(textureOf(sheet).written).toEqual([]);
    place = sheet.take(place, line(...numbers.with(10, 6).with(300, 7).with(600, 8)));
    sheet.send();
    expect(textureOf(sheet).written).toEqual([{ from: 0, to: 2 }]);
    expect(copyAt(sheet, 600)[3]).toBe(8);
    // There is room for some more.
    place = sheet.take(place, line(...upTo(1001)));
    sheet.send();
    expect([sheet.texture, place.first, deleted]).toEqual([texture, before.first, []]);
  });

  it("gives a batch that has outgrown its room another one, and that to the next", () => {
    const { sheet, places } = sheetOf(line(1, 2), line(3));
    const [pair, one] = places;
    if (!pair || !one) throw new Error("no places");
    const more = sheet.take(pair, line(1, 2, 4));
    sheet.send();
    expect([0, 1, 2].map((copy) => copyAt(sheet, more.first + copy)[3])).toEqual([1, 2, 4]);
    expect(copyAt(sheet, one.first)[3]).toBe(3);
    expect(sheet.give(line(5, 6)).first).toBe(pair.first);
  });

  it("makes its texture anew where there is no room left, with all that it had", () => {
    const { sheet, deleted } = sheetOf(line(...upTo(256)));
    const { texture } = sheet;
    const next = sheet.give(line(7));
    sheet.send();
    expect(deleted).toEqual([texture]);
    expect([copyAt(sheet, 255)[3], copyAt(sheet, next.first)[3]]).toEqual([256, 7]);
  });

  it("makes it once for batches that it was told of", () => {
    const { gl, deleted } = anyGl();
    const sheet = new CopySheet(gl);
    const batches = [line(...upTo(200)), line(...upTo(100)), line(1)];
    sheet.reserve(batches.map(({ count }) => count));
    for (const batch of batches) {
      sheet.give(batch);
      sheet.send();
    }
    expect(deleted).toEqual([]);
  });
});
