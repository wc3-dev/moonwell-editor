<script lang="ts">
/**
 * How the map shows, behind one button: each kind of placed thing, the regions and the cameras, the rest of World Editor's
 * View menu (the terrain, water, light, fog, grid, pathing and minimap), the hour it is lit at, and the graphics mode.
 */
import Eye from "@lucide/svelte/icons/eye";
import { Popover } from "bits-ui";
import type { ThingKind } from "../bridge/index.ts";
import {
  ColorPicker,
  hexText,
  numberOf,
  Popover as PopoverUnder,
  TextButton,
  t,
} from "../controls/index.ts";
import { graphicsModes, settings } from "../settings/index.ts";
import { noon } from "./drawnMap.svelte.ts";
import { grids, kindsSwitched, pathings, type Switch, switched } from "./layers.ts";
import { clock } from "./light/values.ts";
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

const layers = $derived(editor.layers);
const { sight } = $derived(editor);
const gridColor = $derived(hexText(sight.gridColor));
/** The button of the grid's colour, while its picker is open. */
let coloring = $state.raw<HTMLElement | null>(null);
</script>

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

<Popover.Root
  onOpenChange={(open) => {
    // The picker goes with the menu, whose next button is another one.
    if (!open) coloring = null;
  }}
>
  <Popover.Trigger
    class="ml-auto flex h-[22px] shrink-0 items-center gap-1.5 rounded-ui px-2 text-soft hover:bg-hover hover:text-normal aria-expanded:bg-raised"
    title={t("terrain.layers")}
    aria-label={t("terrain.view")}
  >
    <Eye size={14} />
    <span class="max-[860px]:hidden">{t("terrain.view")}</span>
  </Popover.Trigger>
  <Popover.Portal>
    <Popover.Content
      side="bottom"
      align="end"
      sideOffset={4}
      collisionPadding={8}
      class="z-40 w-max max-h-[calc(100vh-80px)] overflow-auto rounded-ui border border-line bg-panel px-2 py-1.5 text-soft outline-none"
      aria-label={t("terrain.layers")}
    >
      <div class="flex gap-3">
        <div class="flex flex-col">
          {#each kinds as { kind, name } (kind)}
            {@render check(name, layers.kinds.has(kind), () => (editor.layers = kindsSwitched(layers, kind)))}
          {/each}
          {#each marks as { layer, name } (layer)}
            {@render check(name, layers[layer], () => (editor.layers = switched(layers, layer)))}
          {/each}
        </div>
        <div class="flex flex-col">
          {#each others as { layer, name } (layer)}
            {@render check(name, layers[layer], () => (editor.layers = switched(layers, layer)))}
          {/each}
        </div>
      </div>
      <div class="my-1.5 border-t border-line-faint"></div>
      {@render check(t("terrain.minimap"), editor.minimap, () => (editor.minimap = !editor.minimap))}
      {@render check(t("terrain.sight.gizmo"), sight.gizmo, () => (sight.gizmo = !sight.gizmo))}
      {@render check(t("terrain.sight.limit"), sight.ways.limited, sight.switchLimit)}
      {@render check(t("terrain.sight.lock"), sight.ways.locked, sight.switchLock)}
      {@render check(t("terrain.sight.letterbox"), sight.letterbox, () => (sight.letterbox = !sight.letterbox))}
      <div class="my-1.5 border-t border-line-faint"></div>
      <div class="mb-1.5 flex items-center gap-2 px-1.5">
        <span class="w-14 text-faint">{t("terrain.hour")}</span>
        <input
          type="range"
          class="min-w-0 flex-1"
          aria-label={t("terrain.hour")}
          aria-valuetext={clock(sight.hour)}
          min={0}
          max={24}
          step={0.25}
          bind:value={() => sight.hour, editor.showHour}
        />
        <span class="w-9 text-right font-mono text-mono text-normal">{clock(sight.hour)}</span>
        <TextButton disabled={sight.hour === noon} onclick={() => editor.showHour(noon)}>
          {t("terrain.hour.noon")}
        </TextButton>
      </div>
      <div class="flex items-end justify-between gap-2">
        {@render choice(t("terrain.grid"), grids, layers.grid, (grid) => (editor.layers = { ...layers, grid }))}
        <button
          type="button"
          class="mr-1.5 h-[18px] w-7 rounded-ui border border-line hover:border-accent"
          style:background={gridColor}
          title={t("terrain.gridColor")}
          aria-label={t("terrain.gridColor")}
          aria-haspopup="dialog"
          aria-expanded={coloring !== null}
          onclick={({ currentTarget }) => (coloring = coloring ? null : currentTarget)}
        ></button>
      </div>
      {@render choice(
        t("terrain.pathing"),
        pathings,
        layers.pathing,
        (pathing) => (editor.layers = { ...layers, pathing }),
      )}
      {@render choice(
        t("terrain.graphics"),
        graphicsModes,
        settings.graphicsMode,
        (mode) => (settings.graphicsMode = mode),
      )}
      {#if editor.mode !== settings.graphicsMode}
        <p class="mt-1 mb-0 px-1.5 text-faint">
          {t("terrain.graphics.shown", { mode: t(`graphics.${editor.mode}`) })}
        </p>
      {/if}
      {#if coloring}
        <PopoverUnder label={t("terrain.gridColor")} anchor={coloring} onclose={() => (coloring = null)}>
          <ColorPicker
            color={gridColor}
            action={t("terrain.setColor")}
            onpick={(picked) => {
              coloring = null;
              sight.gridColor = numberOf(picked);
            }}
          />
        </PopoverUnder>
      {/if}
    </Popover.Content>
  </Popover.Portal>
</Popover.Root>
