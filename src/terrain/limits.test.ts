import { describe, expect, it } from "vitest";
import { type Cells, lying, quartersOf, snapped } from "./limits.ts";

const radians = (degrees: number) => (degrees * Math.PI) / 180;

describe("the grid", () => {
  it("puts an even texture on its lines and an odd one between them, as the core does", () => {
    expect(snapped([70, 100], [4, 4])).toEqual([64, 128]);
    expect(snapped([70, 100], [2, 2])).toEqual([96, 96]);
    expect(snapped([-10, -70], [2, 2])).toEqual([-32, -96]);
  });

  it("has two places as near to a point in the middle between them: the greater one, or the lesser", () => {
    expect([snapped([32, -32.001], [4, 4]), snapped([32.001, -32], [4, 4], true)]).toEqual([
      [64, 0],
      [0, -64],
    ]);
  });

  it("has a texture turned at 0 and 180 degrees", () => {
    const at = (cells: Cells, degrees: number) =>
      snapped([70, 100], lying(cells, radians(degrees)));
    expect(at([2, 4], 90)).toEqual([96, 128]);
    expect(at([2, 4], 180)).toEqual([64, 96]);
  });

  it("leaves a type without a texture where it is put", () => {
    expect(snapped([70.5, 100], [0, 0])).toEqual([70.5, 100]);
  });
});

it("halfway between two quarters the next one counts", () => {
  const quarters = [0, 44, 45, 225, 315, -45, -46].map((degrees) => quartersOf(radians(degrees)));
  expect(quarters).toEqual([0, 0, 1, 3, 0, 0, 3]);
});
