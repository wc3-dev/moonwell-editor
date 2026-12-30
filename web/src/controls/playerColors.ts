import { playerRules } from "../bridge/index.ts";
import { hexText } from "./color.ts";
import { t } from "./text.ts";

/**
 * The colours of the players, the first player's first (mdlsvensson, 2026-10-27). The ids are what `settings.json` calls them,
 * so they never change.
 */
export const playerColors = [
  { id: "red", name: t("playerColor.red") },
  { id: "blue", name: t("playerColor.blue") },
  { id: "teal", name: t("playerColor.teal") },
  { id: "purple", name: t("playerColor.purple") },
  { id: "yellow", name: t("playerColor.yellow") },
  { id: "orange", name: t("playerColor.orange") },
  { id: "green", name: t("playerColor.green") },
  { id: "pink", name: t("playerColor.pink") },
  { id: "gray", name: t("playerColor.gray") },
  { id: "lightBlue", name: t("playerColor.lightBlue") },
  { id: "darkGreen", name: t("playerColor.darkGreen") },
  { id: "brown", name: t("playerColor.brown") },
  { id: "maroon", name: t("playerColor.maroon") },
  { id: "navy", name: t("playerColor.navy") },
  { id: "turquoise", name: t("playerColor.turquoise") },
  { id: "violet", name: t("playerColor.violet") },
  { id: "wheat", name: t("playerColor.wheat") },
  { id: "peach", name: t("playerColor.peach") },
  { id: "mint", name: t("playerColor.mint") },
  { id: "lavender", name: t("playerColor.lavender") },
  { id: "coal", name: t("playerColor.coal") },
  { id: "snow", name: t("playerColor.snow") },
  { id: "emerald", name: t("playerColor.emerald") },
  { id: "peanut", name: t("playerColor.peanut") },
].map((color, player) => ({ ...color, css: cssOf(playerRules.colors[player] ?? 0) }));

/** Whose colour an id is, 0 for player 1. */
export function playerOf(id: string): number {
  return Math.max(
    playerColors.findIndex((color) => color.id === id),
    0,
  );
}

function cssOf(color: number): string {
  return hexText(color);
}
