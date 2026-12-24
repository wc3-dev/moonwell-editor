<script lang="ts">
/** What of a copy is put down, and turning or mirroring it while it follows the mouse. */
import type { PasteParts } from "../../bridge/index.ts";
import { Toolbar, t } from "../../controls/index.ts";
import { arrangementLooks, choicesOf } from "../looks.ts";
import CheckRow from "../parts/CheckRow.svelte";
import Section from "../parts/Section.svelte";
import type { TerrainEditor } from "../terrain.svelte.ts";

let { editor }: { editor: TerrainEditor } = $props();

const { tools } = $derived(editor);

const parts: { part: keyof PasteParts; name: string }[] = [
  { part: "tiles", name: t("terrain.part.tiles") },
  { part: "heights", name: t("terrain.part.heights") },
  { part: "cliffs", name: t("terrain.part.cliffs") },
  { part: "water", name: t("terrain.part.water") },
  { part: "things", name: t("terrain.part.things") },
];
const turns = choicesOf(arrangementLooks).map(({ of, name, icon }) => ({
  name,
  icon,
  run: () => editor.things.arrange(of),
}));
</script>

<Section title={t("terrain.pasteParts")}>
  <div class="flex flex-col gap-0.5">
    {#each parts as { part, name } (part)}
      <CheckRow
        {name}
        on={tools.parts[part]}
        onchange={(on) => (tools.parts = { ...tools.parts, [part]: on })}
      />
    {/each}
  </div>
  {#if editor.clip.pasting}
    <Toolbar label={t("terrain.arrange")} tools={turns} class="mt-1.5" />
  {/if}
</Section>
