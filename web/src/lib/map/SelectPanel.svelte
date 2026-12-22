<script lang="ts">
/** The Terrain Editor's Select dock: whether a drag chooses placed things or a piece of the terrain, and what is chosen. */
import MousePointer2 from "@lucide/svelte/icons/mouse-pointer-2";
import Scan from "@lucide/svelte/icons/scan";
import type { PlacePlayer } from "../bridge.gen.ts";
import { t } from "../text.ts";
import ChosenPanel from "./ChosenPanel.svelte";
import { buttonClass, headingClass, iconClass } from "./dock.ts";
import PastePanel from "./PastePanel.svelte";
import { chosen, mapActions, terrainTools } from "./terrainTools.svelte.ts";

type Props = { players: readonly PlacePlayer[] };

let { players }: Props = $props();

const area = $derived(terrainTools.area);
const kinds = [
  { selects: "things", key: "terrain.selectThings", Icon: MousePointer2 },
  { selects: "area", key: "terrain.selectArea", Icon: Scan },
] as const;

function select(selects: "things" | "area"): void {
  terrainTools.selects = selects;
  terrainTools.area = null;
  if (selects === "area") chosen.things = [];
}
</script>

<section>
  <h3 class={headingClass}>
    <span>{t("terrain.tool")}</span>
    <span>{t(terrainTools.selects === "things" ? "terrain.selectThings" : "terrain.selectArea")}</span>
  </h3>
  <div class="flex gap-0.5" role="group" aria-label={t("terrain.tool")}>
    {#each kinds as { selects, key, Icon } (selects)}
      <button
        type="button"
        class={iconClass(terrainTools.selects === selects)}
        title={t(key)}
        aria-label={t(key)}
        aria-pressed={terrainTools.selects === selects}
        onclick={() => select(selects)}><Icon size={16} /></button
      >
    {/each}
  </div>
</section>
{#if terrainTools.selects === "area"}
  <section class="rounded-ui bg-raised px-2 py-1.5">
    {#if area}
      <p class="m-0 mb-1.5 text-normal">
        {t("terrain.areaSize", { across: area.right - area.left + 1, up: area.top - area.bottom + 1 })}
      </p>
    {:else}
      <p class="m-0 mb-1.5 text-faint">{t("terrain.areaNone")}</p>
    {/if}
    <div class="flex gap-1">
      <button type="button" class="{buttonClass} !bg-field" disabled={!area} onclick={() => mapActions.now?.copy()}
        >{t("mapView.menu.copy")}</button
      >
      <button type="button" class="{buttonClass} !bg-field" onclick={() => mapActions.now?.paste()}
        >{t("mapView.menu.paste")}</button
      >
    </div>
  </section>
{/if}
<ChosenPanel {players} />
{#if terrainTools.pasting || terrainTools.selects === "area"}
  <PastePanel />
{/if}
