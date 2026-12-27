import { describe, expect, it } from "vitest";
import { columnsOf } from "./columns.ts";

/** A thousand columns, each 10 wide but for the third, which is 100. */
const widths = Array.from({ length: 1000 }, (_, at) => (at === 2 ? 100 : 10));
/** Where the column at a place starts. */
const left = (at: number) => at * 10 + (at > 2 ? 90 : 0);

const drawn = (from: number, to: number, kept: number | null = null) =>
  columnsOf(widths, from, to, kept).columns.map(({ at }) => at);

describe("the columns that are drawn", () => {
  it("are those in sight, also in part, a few beside them, and the first and the last", () => {
    expect(drawn(left(500) + 5, left(502) + 5)).toEqual([
      0, 496, 497, 498, 499, 500, 501, 502, 503, 504, 505, 506, 999,
    ]);
    expect(drawn(0, 20)).toEqual([0, 1, 2, 3, 4, 5, 999]);
    expect(drawn(left(2) + 50, left(3))).toEqual([0, 1, 2, 3, 4, 5, 6, 999]);
    expect(drawn(left(998), left(1010))).toEqual([0, 994, 995, 996, 997, 998, 999]);
  });

  it("have one that is kept too, with those a Tab from it goes to", () => {
    expect(drawn(left(500), left(501), 3).slice(0, 5)).toEqual([0, 2, 3, 4, 496]);
    expect(drawn(0, 20, 999)).toEqual([0, 1, 2, 3, 4, 5, 998, 999]);
    expect(drawn(0, 20, 3)).toEqual([0, 1, 2, 3, 4, 5, 999]);
  });

  it("say how much room the others take, so that all stand where they would", () => {
    const { columns, after } = columnsOf(widths, left(500), left(501), 5);
    expect(columns.filter(({ skipped }) => skipped > 0)).toEqual([
      { at: 4, skipped: left(4) - left(1) },
      { at: 496, skipped: left(496) - left(7) },
      { at: 999, skipped: left(999) - left(505) },
    ]);
    expect(after).toBe(0);
  });
});
