<script lang="ts">
/** The theme scripts are drawn in, which is one of their own (mdlsvensson, 2026-10-31), each with a few of its colours. */
import { Select, t } from "../controls/index.ts";
import {
  codeColors,
  codeThemes,
  currentCodeTheme,
  loadCodeThemes,
  settings,
  standsIn,
} from "../settings/index.ts";

const theme = $derived(currentCodeTheme());
const options = codeThemes.map(({ id, name }) => ({ value: id, label: name }));
// The colours a theme is known by in the list.
const swatch = ["bg", "fg", "keyword", "function", "string", "number", "comment"] as const;

let colors = $state.raw<Map<string, ReturnType<typeof codeColors>>>(new Map());
void loadCodeThemes().then((all) => {
  colors = new Map(all.map((theme) => [theme.id, codeColors(theme)]));
});
</script>

{#snippet leading(id: string)}
  <span class="mr-1 flex shrink-0 overflow-hidden rounded-ui border border-line">
    {#each swatch as token (token)}
      <span class="h-4 w-2.5" style:background={colors.get(id || theme.id)?.[token]}></span>
    {/each}
  </span>
{/snippet}

<div class="w-72">
  <Select
    label={t("settings.codeTheme")}
    {options}
    value={standsIn("codeTheme") ? "" : theme.id}
    missing={theme.name}
    onpick={(id) => (settings.codeTheme = id)}
    {leading}
  />
</div>
