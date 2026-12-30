/** The game's packed colours, as the shaders take them: each part from 0 to 1. */
import { playerRules } from "../../bridge/index.ts";

/** Red, green and blue, from 0 to 1. */
export type Rgb = readonly [red: number, green: number, blue: number];

/** A colour 0xRRGGBB as red, green and blue. */
export function rgb(color: number): [number, number, number] {
  return [((color >>> 16) & 255) / 255, ((color >>> 8) & 255) / 255, (color & 255) / 255];
}

/** A colour 0xAARRGGBB as red, green, blue and alpha. */
export function argb(color: number): [number, number, number, number] {
  return [...rgb(color), ((color >>> 24) & 255) / 255];
}

/** The team colour of a player (0 for player 1): player 1's for a thing without one, the neutral one after the last. */
export function teamColor(player: number): [number, number, number] {
  return rgb(playerRules.colors[Math.max(player, 0)] ?? playerRules.neutralColor);
}
