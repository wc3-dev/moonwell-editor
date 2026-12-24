<script lang="ts">
/** The map's cliff types, one of which the cliff tools make. */
import { t } from "../../controls/index.ts";
import { Picture } from "../../lists/index.ts";
import Section from "../parts/Section.svelte";
import type { TerrainEditor } from "../terrain.svelte.ts";

let { editor }: { editor: TerrainEditor } = $props();

const { tools } = $derived(editor);
const cliffs = $derived(editor.offers.palette?.cliffs ?? []);
</script>

{#if cliffs.length > 0}
  <Section title={t("terrain.cliffType")}>
    <div class="flex flex-col gap-1">
      {#each cliffs as { id, name, texture }, number (number)}
        {@const picked = number === tools.cliffType}
        <button
          type="button"
          class="flex items-center gap-2 rounded-ui border px-1.5 py-1 text-left {picked
            ? 'border-accent bg-accent-background text-accent-text'
            : 'border-transparent bg-raised text-soft hover:text-normal'}"
          title={id}
          aria-pressed={picked}
          onclick={() => tools.useCliffType(number)}
        >
          <Picture path={texture} class="size-6" />
          <span class="truncate">{name}</span>
        </button>
      {/each}
    </div>
  </Section>
{/if}
