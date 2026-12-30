/** A theme on the page: each of its colours is a CSS variable, which the classes' colours are made of (`uno.config.ts`). */
import { type ColorKey, colorKeys, type Theme } from "./format.ts";

/** The CSS variable of a colour: `state.warningBackground` is `--state-warning-background`. */
export function cssName(key: ColorKey): string {
  return `--${key.replace(".", "-").replace(/[A-Z]/g, (letter) => `-${letter.toLowerCase()}`)}`;
}

const pageKeys = colorKeys.filter((key) => !key.startsWith("terminal."));

/** A theme's colours as CSS variables, all but the terminal's. */
export function themeVariables({ colors }: Theme): Record<string, string> {
  return Object.fromEntries(pageKeys.map((key) => [cssName(key), colors[key]]));
}

/** Puts a theme on the page. */
export function putOn(theme: Theme): void {
  const page = document.documentElement;
  for (const [name, color] of Object.entries(themeVariables(theme))) {
    page.style.setProperty(name, color);
  }
  page.dataset.scheme = theme.type;
}
