import { expect, it } from "vitest";
import { FrameRate } from "./frameRate.ts";

it("tells the frames a second, twice a second, and counts nothing of a break", () => {
  const told: number[] = [];
  const rate = new FrameRate((now) => told.push(now));
  const draw = (from: number, frames: number, apart: number) => {
    for (let frame = 0; frame <= frames; frame++) rate.drew(from + frame * apart);
  };
  draw(0, 99, 5);
  expect(told).toEqual([]);
  rate.drew(500);
  expect(told).toEqual([200]);
  rate.restart();
  draw(60_000, 20, 50);
  expect(told).toEqual([200, 20, 20]);
});
