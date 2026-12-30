import { describe, expect, it } from "vitest";
import { clicked } from "./choosing.ts";

describe("choosing from a list", () => {
  const list = [1, 2, 3, 4, 5];

  it("is one, with Ctrl one more or one less, and with Shift all up to it", () => {
    expect(clicked(list, [1, 2], 2, 4)).toEqual([4]);
    expect(clicked(list, [1], 1, 4, { ctrlKey: true })).toEqual([1, 4]);
    expect(clicked(list, [1, 4], 4, 1, { ctrlKey: true })).toEqual([4]);
    expect(clicked(list, [4], 4, 2, { shiftKey: true })).toEqual([2, 3, 4]);
    // The one picked last may be filtered out.
    expect(clicked(list, [9], 9, 2, { shiftKey: true })).toEqual([2]);
    // Or the clicked key may not be in the list.
    expect(clicked(list, [2], 2, 9, { shiftKey: true })).toEqual([9]);
  });
});
