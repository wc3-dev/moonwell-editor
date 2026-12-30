import { describe, expect, it } from "vitest";
import {
  clock,
  colorOfHex,
  hexOfColor,
  hourBetween,
  lineOf,
  placeOf,
  readClock,
  standOf,
  valueAt,
} from "./values.ts";

describe("an hour", () => {
  it("shows as on a clock", () => {
    expect([0, 6.5, 17.999, 24].map(clock)).toEqual(["00:00", "06:30", "18:00", "24:00"]);
  });

  it("is read as a clock has it, or as a number", () => {
    expect([" 6:30", "18.25", "18,25", "7", "24"].map(readClock)).toEqual([
      6.5, 18.25, 18.25, 7, 24,
    ]);
    expect(["", "25", "-1", "6:75", "noon", "1,500"].map(readClock)).toEqual(Array(6).fill(null));
  });
});

describe("a colour", () => {
  it("goes to its code and back, cut off where a screen has no more", () => {
    expect(hexOfColor([1, 0.5, 0])).toBe("#ff8000");
    expect(hexOfColor([1.8, -0.2, 0])).toBe("#ff0000");
    expect(hexOfColor(colorOfHex("#12ab3f"))).toBe("#12ab3f");
  });
});

describe("where a lamp stands", () => {
  it("is its bearing from the north and its height over the horizon", () => {
    expect(standOf([0, 0])).toEqual({ bearing: 0, height: 90 });
    // Its place does not say which way one straight up faces.
    expect(standOf([0, 0], 135)).toEqual({ bearing: 135, height: 90 });
    expect(standOf([1, 0])).toEqual({ bearing: 90, height: 0 });
    expect(standOf([0, -1])).toEqual({ bearing: 180, height: 0 });
    const { bearing, height } = standOf(placeOf({ bearing: 213.9, height: 54.5 }));
    expect([bearing, height].map((each) => Math.round(each * 1000) / 1000)).toEqual([213.9, 54.5]);
  });
});

describe("a value over the day", () => {
  it("lets a first point that is later than midnight go to another hour", () => {
    const points = [
      { hour: 4, value: [1] },
      { hour: 18, value: [0] },
    ];
    expect(hourBetween(points, 0, 2)).toBe(2);
  });
  const points = [
    { hour: 0, value: [1] },
    { hour: 6, value: [3] },
    { hour: 18, value: [0] },
  ];

  it("goes straight from point to point, and stays after the last", () => {
    const value = { points, line: null };
    expect([0, 3, 6, 12, 18, 24].map((hour) => valueAt(value, hour))).toEqual([
      [1],
      [2],
      [3],
      [1.5],
      [0],
      [0],
    ]);
    expect(lineOf(value).map(({ hour }) => hour)).toEqual([0, 0, 6, 18, 24]);
  });

  it("follows the line of a curve", () => {
    const value = { points, line: [[0], [4], [0]] };
    expect([0, 6, 12, 24].map((hour) => valueAt(value, hour))).toEqual([[0], [2], [4], [0]]);
  });

  it("lets a point go no further than those beside it, and leaves the first at midnight", () => {
    expect(hourBetween(points, 1, 12)).toBe(12);
    expect(hourBetween(points, 1, 20)).toBeCloseTo(18 - 1 / 60);
    expect(hourBetween(points, 1, -4)).toBeCloseTo(1 / 60);
    expect(hourBetween(points, 2, 40)).toBe(24);
    expect(hourBetween(points, 0, 5)).toBe(0);
  });
});
