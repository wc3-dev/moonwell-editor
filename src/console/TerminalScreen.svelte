<script lang="ts">
/** The screen of one tab. It stays on the page while it does not show, with its text. */
import { t } from "../controls/index.ts";
import { currentTheme, legible, type Theme } from "../settings/index.ts";
import type { Tab, Terminals } from "./terminals.svelte.ts";

let { terminals, tab }: { terminals: Terminals; tab: Tab } = $props();

/** The commands whose keys a shell does not get: the palette's, the terminal's own, and those to the pages. */
const leaves = [
  ...["commandPalette", "terminal", "nextPage", "previousPage"],
  ...["showTerrain", "showTriggers", "showObjects", "showSounds"],
  ...["showScripts", "showFiles", "showAi"],
].join(" ");

function attach(element: HTMLElement): () => void {
  const sized = new ResizeObserver(() => tab.screen?.fit());
  sized.observe(element);
  void terminals.start(tab, element);
  return () => {
    sized.disconnect();
    tab.screen?.dispose();
  };
}

/**
 * A theme's colours for the terminal, by the names that xterm.js has for them: the theme's own but for the selection, and the
 * letter under the cursor, which is black in xterm.js.
 */
function colorsOf({ colors }: Theme): Record<string, string> {
  const area = "terminal.";
  const own = Object.entries(colors).filter(([key]) => key.startsWith(area));
  const named = own.map(([key, color]) => {
    const name = key.slice(area.length);
    return [name === "selection" ? "selectionBackground" : name, color];
  });
  const cursorAccent = legible(colors["terminal.background"], colors["terminal.cursor"]);
  return { ...Object.fromEntries(named), cursorAccent };
}
const colors = $derived(colorsOf(currentTheme()));
$effect(() => tab.screen?.wear(colors));
</script>

<div
  class="absolute inset-0 {terminals.shown === tab ? '' : 'invisible'}"
  role="tabpanel"
  aria-label={tab.name || t("terminal.label")}
  data-leaves-keys={leaves}
  {@attach attach}
></div>
