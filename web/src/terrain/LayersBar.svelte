<script lang="ts">
/**
 * What the map shows: a switch for each kind of placed thing, the regions and the cameras, and a list with the rest of
 * World Editor's View menu (the terrain, water, light, fog, grid, pathing and minimap) and the graphics mode.
 */
import SlidersHorizontal from "@lucide/svelte/icons/sliders-horizontal";
import { Popover } from "bits-ui";
import type { GraphicsMode, ThingKind } from "../bridge/index.ts";
import { graphics, t } from "../controls/index.ts";
import { grids, kindSwitched, pathings, type Switch, switched } from "./layers.ts";
import type { TerrainEditor } from "./terrain.svelte.ts";

let { editor }: { editor: TerrainEditor } = $props();

const kinds: { kind: ThingKind; name: string }[] = [
  { kind: "doodad", name: t("terrain.layer.doodads") },
  { kind: "destructable", name: t("terrain.layer.destructables") },
  { kind: "unit", name: t("terrain.layer.units") },
  { kind: "item", name: t("terrain.layer.items") },
  { kind: "startLocation", name: t("terrain.layer.startLocations") },
];
const marks: { layer: Switch; name: string }[] = [
  { layer: "regions", name: t("terrain.layer.regions") },
  { layer: "cameras", name: t("terrain.layer.cameras") },
];
const others: { layer: Switch; name: string }[] = [
  { layer: "terrain", name: t("terrain.layer.terrain") },
  { layer: "water", name: t("terrain.layer.water") },
  { layer: "shadows", name: t("terrain.layer.shadows") },
  { layer: "lighting", name: t("terrain.layer.lighting") },
  { layer: "fog", name: t("terrain.layer.fog") },
  { layer: "bounds", name: t("terrain.layer.bounds") },
  { layer: "wireframe", name: t("terrain.layer.wireframe") },
];
const modes: { of: GraphicsMode; name: string }[] = [
  { of: "sd", name: t("graphics.sd") },
  { of: "hd", name: t("graphics.hd") },
  { of: "de", name: t("graphics.de") },
];

const layers = $derived(editor.layers);
</script>

{#snippet strip(name: string, on: boolean, onclick: () => void)}
  <button
    type="button"
    class="rounded-ui bg-raised px-2 py-px {on ? 'text-normal' : 'text-muted line-through'}"
    aria-pressed={on}
    {onclick}>{name}</button
  >
{/snippet}

{#snippet check(name: string, on: boolean, onchange: () => void)}
  <label class="flex cursor-pointer items-center gap-2 rounded-ui px-1.5 py-px hover:bg-hover">
    <input type="checkbox" checked={on} {onchange} />{name}
  </label>
{/snippet}

{#snippet choice<Of>(label: string, all: { of: Of; name: string }[], now: Of, pick: (of: Of) => void)}
  <div class="mt-1 flex items-center gap-2 px-1.5">
    <span class="w-14 text-faint">{label}</span>
    <div class="flex gap-0.5" role="group" aria-label={label}>
      {#each all as { of, name } (of)}
        <button
          type="button"
          class="rounded-ui border px-1.5 {of === now
            ? 'border-accent bg-accent-background text-accent-text'
            : 'border-transparent bg-raised text-muted hover:text-normal'}"
          aria-pressed={of === now}
          onclick={() => pick(of)}>{name}</button
        >
      {/each}
    </div>
  </div>
{/snippet}

<div class="absolute right-3 top-3 flex flex-wrap justify-end gap-1" role="group" aria-label={t("terrain.layers")}>
  {#each kinds as { kind, name } (kind)}
    {@render strip(name, layers.kinds.has(kind), () => (editor.layers = kindSwitched(layers, kind)))}
  {/each}
  {#each marks as { layer, name } (layer)}
    {@render strip(name, layers[layer], () => (editor.layers = switched(layers, layer)))}
  {/each}
  <Popover.Root>
    <Popover.Trigger
      class="grid w-7 place-items-center rounded-ui bg-raised text-muted hover:text-normal"
      title={t("terrain.more")}
      aria-label={t("terrain.more")}
    >
      <SlidersHorizontal size={13} />
    </Popover.Trigger>
    <Popover.Portal>
      <Popover.Content
        side="bottom"
        align="end"
        sideOffset={4}
        collisionPadding={8}
        class="z-40 flex w-max flex-col rounded-ui border border-line bg-panel py-1.5 pl-0.5 pr-2 text-soft outline-none"
      >
        {#each others as { layer, name } (layer)}
          {@render check(name, layers[layer], () => (editor.layers = switched(layers, layer)))}
        {/each}
        {@render check(t("terrain.minimap"), editor.minimap, () => (editor.minimap = !editor.minimap))}
        {@render choice(t("terrain.grid"), grids, layers.grid, (grid) => (editor.layers = { ...layers, grid }))}
        {@render choice(
          t("terrain.pathing"),
          pathings,
          layers.pathing,
          (pathing) => (editor.layers = { ...layers, pathing }),
        )}
        {@render choice(t("terrain.graphics"), modes, graphics.mode, (mode) => (graphics.mode = mode))}
        {#if editor.mode !== graphics.mode}
          <p class="mt-1 px-1.5 text-faint">
            {t("terrain.graphics.shown", { mode: t(`graphics.${editor.mode}`) })}
          </p>
        {/if}
      </Popover.Content>
    </Popover.Portal>
  </Popover.Root>
</div>
