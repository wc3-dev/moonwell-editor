import { describe, expect, it } from "vitest";
import { rgb } from "./fog.ts";

describe("rgb", () => {
  it("reads a colour's red from its high byte", () => {
    expect(rgb(0xff8000)).toEqual([1, 128 / 255, 0]);
  });
});
