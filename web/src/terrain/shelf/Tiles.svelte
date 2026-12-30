<script lang="ts">
/** The tiles to paint with: the map's, then the others of its tileset, which the map gets once one is painted. */
import { type GroundTile, toolRules } from "../../bridge/index.ts";
import { Section, TilePicture, t } from "../../controls/index.ts";
import { iconAddress } from "../../lists/index.ts";
import type { TerrainEditor } from "../terrain.svelte.ts";

let { editor }: { editor: TerrainEditor } = $props();

const { tools } = $derived(editor);
const tiles = $derived(editor.offers.palette?.tiles ?? []);
const own = $derived(tiles.filter(({ inMap }) => inMap));
const others = $derived(tiles.filter(({ inMap }) => !inMap));
</script>

{#snippet all(tiles: GroundTile[])}
  <div class="grid grid-cols-[repeat(auto-fill,minmax(58px,1fr))] gap-1.5">
    {#each tiles as { id, name, texture, inMap } (id)}
      {@const picked = id === tools.tile}
      <button
        type="button"
        class="flex min-w-0 flex-col gap-0.5 text-left text-small {picked
          ? 'text-accent-text'
          : 'text-soft hover:text-normal'}"
        title={inMap ? name : t("terrain.tileAdds", { name })}
        aria-pressed={picked}
        onclick={() => tools.useTile(id)}
      >
        <TilePicture
          address={iconAddress(texture)}
          class="aspect-square w-full border-2 {picked ? 'border-accent' : 'border-transparent'} {inMap
            ? ''
            : 'opacity-60'}"
        />
        <span class="truncate">{name}</span>
      </button>
    {/each}
  </div>
{/snippet}

<Section title={t("terrain.tiles")} note={t("terrain.tilesUsed", { used: own.length, most: toolRules.mostTiles })}>
  {@render all(own)}
</Section>
{#if others.length > 0}
  <Section title={t("terrain.moreTiles")}>{@render all(others)}</Section>
{/if}
