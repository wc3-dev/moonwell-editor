/** For the tests of a subject's page: every area of it, side by side and without the window around them. */
import { render } from "@testing-library/svelte";
import type { Page, Subject } from "./index.ts";

/** Shows what a page has for each area, and what its subject asks. */
export function showPage(
  { toolbar, contents, stage, shelf, inspector }: Page,
  dialogs?: Subject["dialogs"],
): void {
  for (const area of [toolbar, contents, stage, shelf, inspector, dialogs]) {
    if (area) render(area.component, area.props);
  }
}
