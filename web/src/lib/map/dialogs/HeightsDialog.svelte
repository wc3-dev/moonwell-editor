<script lang="ts">
/** The changes to the whole ground: its cliff levels moved, its heights and tile variations made anew, doodads put on it. */
import { terrainThing, terrainWhole } from "../../api.ts";
import type { WholeChange } from "../../bridge.gen.ts";
import { t, tCount } from "../../text.ts";
import Dialog from "../../ui/Dialog.svelte";
import { buttonClass } from "../dock.ts";
import NumberRow from "../NumberRow.svelte";
import { mapActions, terrainTools } from "../terrainTools.svelte.ts";

type Props = { mode: string; onclose: () => void };

let { mode, onclose }: Props = $props();

let levels = $state(1);
let height = $state(0);
let noise = $state(0);
let inArea = $state(terrainTools.area !== null);
let said = $state("");
let refused = $state("");
let busy = $state(false);

const area = $derived(inArea ? terrainTools.area : null);

async function apply(
  change: () => Promise<WholeChange>,
  says: (count: number) => string,
): Promise<void> {
  busy = true;
  said = "";
  refused = "";
  const result = await mapActions.now?.whole(change);
  busy = false;
  if (typeof result === "string") refused = result;
  else if (result) said = says(result.changed);
}

async function settle(): Promise<void> {
  busy = true;
  said = "";
  refused = (await mapActions.now?.things(() => terrainThing.settle([]))) ?? "";
  busy = false;
  if (!refused) said = t("terrain.heights.settled");
}
const corners = (count: number) => tCount("terrain.changedCorners", count);
</script>

<Dialog title={t("terrain.menu.heights")} oncancel={onclose} focus={false}>
  <div class="grid grid-cols-[minmax(0,1fr)_90px_110px] items-center gap-x-2 gap-y-1.5">
    <NumberRow label={t("terrain.heights.levels")} value={levels} min={-14} max={14} step={1} onset={(to) => (levels = Math.round(to))} />
    <button
      type="button"
      class={buttonClass}
      disabled={busy || levels === 0}
      onclick={() =>
        apply(
          () => terrainWhole.adjustCliffs(levels, mode),
          (count) => tCount("terrain.heights.moved", count),
        )}>{t("terrain.heights.move")}</button
    >
    <NumberRow label={t("terrain.heights.height")} value={height} step={16} onset={(to) => (height = to)} />
    <span></span>
    <NumberRow label={t("terrain.heights.noise")} value={noise} min={0} max={512} step={8} onset={(to) => (noise = to)} />
    <button
      type="button"
      class={buttonClass}
      disabled={busy}
      onclick={() => apply(() => terrainWhole.resetHeights(height, noise, mode, area), corners)}
      >{t("terrain.heights.reset")}</button
    >
    <span class="col-span-2">{t("terrain.heights.variations")}</span>
    <button
      type="button"
      class={buttonClass}
      disabled={busy}
      onclick={() => apply(() => terrainWhole.resetVariations(mode, area), corners)}
      >{t("terrain.heights.reset")}</button
    >
    {#if terrainTools.area}
      <label class="col-span-3 flex items-center gap-2"
        ><input type="checkbox" bind:checked={inArea} />{t("terrain.heights.inArea")}</label
      >
    {/if}
    <span class="col-span-2">{t("terrain.heights.settle")}</span>
    <button type="button" class={buttonClass} disabled={busy} onclick={settle}>{t("terrain.heights.reset")}</button>
  </div>
  {#if said}<p class="mb-0 mt-2 text-normal" role="status">{said}</p>{/if}
  {#if refused}<p class="mb-0 mt-2 text-warning">{refused}</p>{/if}
</Dialog>
