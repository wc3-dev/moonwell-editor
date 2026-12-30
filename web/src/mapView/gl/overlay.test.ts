import { describe, expect, it } from "vitest";
import { gridSpacing, pathingMask, readPathing } from "./overlay.ts";

describe("gridSpacing", () => {
  it("is World Editor's large, medium and small grids, and none", () => {
    expect(["none", "large", "medium", "small"].map((each) => gridSpacing(each as never))).toEqual([
      0, 512, 128, 32,
    ]);
  });
});

describe("pathingMask", () => {
  it("paints not walkable red, not flyable green and not buildable blue", () => {
    expect(pathingMask("ground")).toEqual([0x02, 0x04, 0x08]);
  });

  it("paints what ships cannot float on in the naval view", () => {
    expect(pathingMask("naval")).toEqual([0x40, 0, 0]);
    expect(pathingMask("none")).toEqual([0, 0, 0]);
  });
});

describe("readPathing", () => {
  it("reads the cells after their size, and nothing from a map without them", () => {
    const bytes = new Uint8Array(8 + 6);
    new DataView(bytes.buffer).setInt32(0, 3, true);
    new DataView(bytes.buffer).setInt32(4, 2, true);
    bytes.set([1, 2, 3, 4, 5, 6], 8);

    expect(readPathing(bytes.buffer)).toEqual({
      columns: 3,
      rows: 2,
      cells: Uint8Array.of(1, 2, 3, 4, 5, 6),
    });
    expect(readPathing(new ArrayBuffer(8))).toBeNull();
    expect(readPathing(bytes.buffer.slice(0, 12))).toBeNull();
  });
});
