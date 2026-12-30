import { expect, it } from "vitest";
import { hexOf, hsvOf, readColor } from "./color.ts";

it("a colour is read with or without its #, in any case, and nothing else is", () => {
  expect([readColor("#FFCC00"), readColor(" 40da00 ")]).toEqual(["#ffcc00", "#40da00"]);
  expect(["#fc0", "gold", "#ffcc0g"].map(readColor)).toEqual([null, null, null]);
});

it("a colour of the picker is one of CSS, and back", () => {
  expect(hexOf({ hue: 0, saturation: 1, value: 1 })).toBe("#ff0000");
  expect(hexOf({ hue: 120, saturation: 1, value: 1 })).toBe("#00ff00");
  expect(hexOf({ hue: 240, saturation: 1, value: 1 })).toBe("#0000ff");
  expect(hexOf({ hue: 200, saturation: 0, value: 1 })).toBe("#ffffff");
  expect(hexOf({ hue: 200, saturation: 0.5, value: 0 })).toBe("#000000");
  for (const hex of ["#ffcc00", "#c3dbff", "#aeaeae", "#40da00", "#7c2abb", "#87ceeb"]) {
    expect(hexOf(hsvOf(hex))).toBe(hex);
  }
});

it("a grey keeps the hue the picker had", () => {
  expect(hsvOf("#808080", 210).hue).toBe(210);
});
