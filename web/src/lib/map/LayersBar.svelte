<script lang="ts">
/**
 * What the map shows: a switch for each kind of placed thing, the regions and the cameras, and a list with the rest of
 * World Editor's View menu (the terrain, water, light, fog, grid, pathing and minimap).
 */
import SlidersHorizontal from "@lucide/svelte/icons/sliders-horizontal";
import { type TextKey, t } from "../text.ts";
import Popover from "../ui/Popover.svelte";
import type { Layers } from "./gl/renderer.ts";
import { grids, mapLayers, pathings } from "./mapLayers.svelte.ts";
import type { ThingKind } from "./scene.ts";

const thingLayers: { kind: ThingKind; key: TextKey }[] = [
  { kind: "Doodad", key: "mapView.layer.doodads" },
  { kind: "Destructable", key: "mapView.layer.destructables" },
  { kind: "Unit", key: "mapView.layer.units" },
  { kind: "Item", key: "mapView.layer.items" },
  { kind: "StartLocation", key: "mapView.layer.startLocations" },
];

type Switch = {
  [Key in keyof Layers]: Layers[Key] extends boolean ? Key : never;
}[keyof Layers];
const marks: { layer: Switch; key: TextKey }[] = [
  { layer: "regions", key: "mapView.layer.regions" },
  { layer: "cameras", key: "mapView.layer.cameras" },
];
const others: { layer: Switch; key: TextKey }[] = [
  { layer: "terrain", key: "mapView.layer.terrain" },
  { layer: "water", key: "mapView.layer.water" },
  { layer: "shadows", key: "mapView.layer.shadows" },
  { layer: "lighting", key: "mapView.layer.lighting" },
  { layer: "fog", key: "mapView.layer.fog" },
  { layer: "bounds", key: "mapView.layer.bounds" },
  { layer: "wireframe", key: "mapView.layer.wireframe" },
];

const layers = $derived(mapLayers.now);
let button = $state<HTMLButtonElement>();
let open = $state(false);

function toggle(kind: ThingKind): void {
  const kinds = new Set(layers.kinds);
  if (!kinds.delete(kind)) kinds.add(kind);
  mapLayers.now = { ...layers, kinds };
}
</script>

{#snippet strip(key: TextKey, on: boolean, onclick: () => void)}
  <button
    type="button"
    class="rounded-ui bg-raised px-2 py-px {on ? 'text-normal' : 'text-muted line-through'}"
    aria-pressed={on}
    {onclick}>{t(key)}</button
  >
{/snippet}

{#snippet choices(label: TextKey, names: TextKey[], at: number, pick: (at: number) => void)}
  <div class="mt-1 flex items-center gap-2 px-1.5">
    <span class="w-14 text-faint">{t(label)}</span>
    <div class="flex gap-0.5" role="group" aria-label={t(label)}>
      {#each names as name, index (name)}
        <button
          type="button"
          class="rounded-ui border px-1.5 {index === at
            ? 'border-accent bg-accent-background text-accent-text'
            : 'border-transparent bg-raised text-muted hover:text-normal'}"
          aria-pressed={index === at}
          onclick={() => pick(index)}>{t(name)}</button
        >
      {/each}
    </div>
  </div>
{/snippet}

<div class="absolute right-3 top-3 flex flex-wrap justify-end gap-1" role="group" aria-label={t("mapView.layers")}>
  {#each thingLayers as each (each.kind)}
    {@render strip(each.key, layers.kinds.has(each.kind), () => toggle(each.kind))}
  {/each}
  {#each marks as { layer, key } (layer)}
    {@render strip(key, layers[layer], () => (mapLayers.now = { ...layers, [layer]: !layers[layer] }))}
  {/each}
  <button
    type="button"
    class="grid w-7 place-items-center rounded-ui bg-raised text-muted hover:text-normal"
    title={t("mapView.more")}
    aria-label={t("mapView.more")}
    aria-expanded={open}
    bind:this={button}
    onclick={() => (open = !open)}
  >
    <SlidersHorizontal size={13} />
  </button>
</div>
{#if open && button}
  <Popover anchor={button} onclose={() => (open = false)}>
    <div class="flex flex-col py-1 pr-1.5">
      {#each others as { layer, key } (layer)}
        <label class="flex cursor-pointer items-center gap-2 rounded-ui px-1.5 py-px hover:bg-hover">
          <input
            type="checkbox"
            checked={layers[layer]}
            onchange={() => (mapLayers.now = { ...layers, [layer]: !layers[layer] })}
          />{t(key)}
        </label>
      {/each}
      <label class="flex cursor-pointer items-center gap-2 rounded-ui px-1.5 py-px hover:bg-hover">
        <input type="checkbox" bind:checked={mapLayers.minimap} />{t("mapView.minimap")}
      </label>
      {@render choices(
        "mapView.grid",
        ["mapView.grid.none", "mapView.grid.large", "mapView.grid.medium", "mapView.grid.small"],
        grids.indexOf(layers.grid),
        (at) => (mapLayers.now = { ...layers, grid: grids[at] ?? "none" }),
      )}
      {@render choices(
        "mapView.pathing",
        ["mapView.pathing.none", "mapView.pathing.ground", "mapView.pathing.naval"],
        pathings.indexOf(layers.pathing),
        (at) => (mapLayers.now = { ...layers, pathing: pathings[at] ?? "none" }),
      )}
    </div>
  </Popover>
{/if}
