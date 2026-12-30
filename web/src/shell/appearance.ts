import { untrack } from "svelte";
import { settingsRules } from "../bridge/index.ts";
import { putOn, remember, remembered, type Theme, themeVariables } from "../settings/index.ts";
import type { Frame } from "./frame.svelte.ts";

/**
 * Puts a theme on the page and on the window around it, and keeps it: the window starts in the colours of the theme that
 * showed last, before there is a page (mdlsvensson, 2026-11-03).
 */
export function wear(theme: Theme, frame: Frame): void {
  putOn(theme);
  frame.wear(theme);
  const last = { id: theme.id, scheme: theme.type, vars: themeVariables(theme) };
  untrack(() => {
    const kept = remembered(settingsRules.lastTheme);
    if (JSON.stringify(kept) !== JSON.stringify(last)) remember(settingsRules.lastTheme, last);
  });
}
