<script lang="ts">
/**
 * The placed things chosen on the map: how many or which, the player or size they have, and what can be done to all of
 * them at once. The rest of their properties are in a dialog.
 */
import ClipboardPaste from "@lucide/svelte/icons/clipboard-paste";
import Copy from "@lucide/svelte/icons/copy";
import Locate from "@lucide/svelte/icons/locate";
import RotateCcw from "@lucide/svelte/icons/rotate-ccw";
import RotateCw from "@lucide/svelte/icons/rotate-cw";
import Scissors from "@lucide/svelte/icons/scissors";
import Trash from "@lucide/svelte/icons/trash";
import TrianglesV from "@lucide/svelte/icons/triangles-centerline-dashed-horizontal";
import TrianglesH from "@lucide/svelte/icons/triangles-centerline-dashed-vertical";
import type { Component } from "svelte";
import { terrainThing } from "../api.ts";
import type { PlacePlayer } from "../bridge.gen.ts";
import { type TextKey, t } from "../text.ts";
import { boxClass, buttonClass, iconClass } from "./dock.ts";
import NumberRow from "./NumberRow.svelte";
import type { PlacedThing } from "./scene.ts";
import { chosen, mapActions, terrainTools } from "./terrainTools.svelte.ts";

type Props = { players: readonly PlacePlayer[] };

let { players }: Props = $props();

const things = $derived(chosen.things);
const units = $derived(things.filter((thing) => thing.kind === "Unit"));
const doodads = $derived(
  things.filter((thing) => thing.kind === "Doodad" || thing.kind === "Destructable"),
);
const ids = (of: readonly PlacedThing[]) => of.map((thing) => thing.number);

/** The value all of `of` have; null when they differ, or for none. */
function common(of: readonly PlacedThing[], value: (thing: PlacedThing) => number): number | null {
  const [first] = of;
  if (!first) return null;
  const least = value(first);
  return of.every((thing) => Math.abs(value(thing) - least) < 1e-4) ? least : null;
}
const owner = $derived(common(units, (thing) => thing.owner));
const scale = $derived(common(doodads, (thing) => thing.scaleX));
const facing = $derived(
  common(things, (thing) => ((((thing.facing * 180) / Math.PI) % 360) + 360) % 360),
);

type Act = { key: TextKey; Icon: Component<{ size?: number }>; run: () => void };
const acts: Act[] = [
  { key: "terrain.turnLeft", Icon: RotateCcw, run: () => mapActions.now?.arrange("Left") },
  { key: "terrain.turnRight", Icon: RotateCw, run: () => mapActions.now?.arrange("Right") },
  { key: "terrain.mirrorX", Icon: TrianglesH, run: () => mapActions.now?.arrange("MirrorX") },
  { key: "terrain.mirrorY", Icon: TrianglesV, run: () => mapActions.now?.arrange("MirrorY") },
  { key: "mapView.menu.cut", Icon: Scissors, run: () => mapActions.now?.cut() },
  { key: "mapView.menu.copy", Icon: Copy, run: () => mapActions.now?.copy() },
  { key: "mapView.menu.paste", Icon: ClipboardPaste, run: () => mapActions.now?.paste() },
  { key: "terrain.lookAt", Icon: Locate, run: () => mapActions.now?.frame() },
  { key: "mapView.menu.remove", Icon: Trash, run: () => mapActions.now?.remove() },
];
</script>

{#if things.length > 0}
  <section class="rounded-ui bg-raised px-2 py-1.5" aria-label={t("terrain.chosen")}>
    <h3 class="mb-1.5 flex gap-2 text-normal">
      <span class="min-w-0 flex-1 truncate"
        >{things.length === 1 ? things[0]?.name : t("mapView.chosen", { count: things.length })}</span
      >
      {#if things.length === 1}<span class="font-mono text-mono text-faint">{things[0]?.typeId}</span>{/if}
    </h3>
    <div class="mb-1.5 flex flex-wrap gap-0.5">
      {#each acts as { key, Icon, run } (key)}
        <button type="button" class="{iconClass(false)} !bg-field" title={t(key)} aria-label={t(key)} onclick={run}>
          <Icon size={14} />
        </button>
      {/each}
    </div>
    <div class="grid grid-cols-[72px_minmax(0,1fr)] items-center gap-x-2 gap-y-1">
      {#if units.length > 0}
        <label class="contents">
          <span class="text-soft">{t("terrain.owner")}</span>
          <select
            class={boxClass}
            value={owner}
            onchange={(event) => {
              const to = Number(event.currentTarget.value);
              void mapActions.now?.things(() => terrainThing.own(ids(units), to));
            }}
          >
            {#each players as player (player.number)}
              <option value={player.number}>{player.name}</option>
            {/each}
          </select>
        </label>
      {/if}
      <NumberRow
        label={t("terrain.facing")}
        value={facing}
        onset={(to) => void mapActions.now?.things(() => terrainThing.face(ids(things), to))}
      />
      {#if doodads.length > 0}
        <NumberRow
          label={t("terrain.scale")}
          value={scale}
          min={0.1}
          max={10}
          step={0.05}
          onset={(to) => void mapActions.now?.things(() => terrainThing.resize(ids(doodads), [to, to, to]))}
        />
      {/if}
    </div>
    <div class="mt-1.5 flex flex-wrap gap-1">
      <button type="button" class="{buttonClass} !bg-field" onclick={() => (terrainTools.dialog = "properties")}
        >{t("terrain.properties")}</button
      >
      {#if doodads.length > 0}
        <button
          type="button"
          class="{buttonClass} !bg-field"
          onclick={() => void mapActions.now?.things(() => terrainThing.settle(ids(doodads)))}
          >{t("terrain.settle")}</button
        >
      {/if}
    </div>
  </section>
{/if}
