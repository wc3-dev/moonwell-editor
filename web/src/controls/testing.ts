/** For the tests of a subject's page: every area of it, side by side and without the window around them. */
import { render } from "@testing-library/svelte";
import type { Page } from "./index.ts";

/** Shows what a page has for each area. */
export function showPage({ toolbar, contents, stage, shelf, inspector }: Page): void {
  for (const area of [toolbar, contents, stage, shelf, inspector]) {
    if (area) render(area.component, area.props);
  }
}
