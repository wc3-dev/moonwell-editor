import { describe, expect, it } from "vitest";
import { fits, gridSpacing, pathingMask } from "./overlay.ts";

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

describe("fits", () => {
  const cells = { columns: 8, rows: 4 };

  it("takes a rectangle inside the cells with its bytes", () => {
    expect(fits(cells, 6, 2, 2, 2, new Uint8Array(4))).toBe(true);
  });

  it("refuses one outside, or with other bytes", () => {
    expect(fits(cells, 7, 0, 2, 1, new Uint8Array(2))).toBe(false);
    expect(fits(cells, 0, -1, 1, 1, new Uint8Array(1))).toBe(false);
    expect(fits(cells, 0, 0, 2, 2, new Uint8Array(3))).toBe(false);
  });
});
