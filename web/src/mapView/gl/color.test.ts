import { describe, expect, it } from "vitest";
import { playerRules } from "../../bridge/index.ts";
import { argb, rgb, teamColor } from "./color.ts";

describe("a packed colour", () => {
  it("has its red in the high byte, its alpha above that", () => {
    expect(rgb(0xff8000)).toEqual([1, 128 / 255, 0]);
    expect(argb(0x33ff8000)).toEqual([1, 128 / 255, 0, 0.2]);
    expect(argb(-1)).toEqual([1, 1, 1, 1]);
  });
});

describe("a team colour", () => {
  it("is the player's, the neutral players' grey after them, and player 1's for a thing of no player", () => {
    expect(teamColor(1)).toEqual(rgb(playerRules.colors[1] ?? 0));
    expect(teamColor(playerRules.neutralHostile)).toEqual(rgb(playerRules.neutralColor));
    expect(teamColor(-1)).toEqual(rgb(playerRules.colors[0] ?? 0));
  });
});
