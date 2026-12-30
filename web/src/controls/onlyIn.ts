import type { GraphicsMode } from "../bridge/index.ts";

/**
 * What marks something that Classic graphics do not have: `HD` where both Reforged and Definitive Edition have it, `RE` or `DE`
 * where one of them alone does (mdlsvensson, 2026-12-25). Undefined for what Classic has.
 */
export function onlyIn(modes: readonly GraphicsMode[]): string | undefined {
  const has = (mode: GraphicsMode) => modes.includes(mode);
  if (has("sd") || modes.length === 0) return undefined;
  return has("hd") && has("de") ? "HD" : has("hd") ? "RE" : "DE";
}
