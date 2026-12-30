<script lang="ts">
/** The shelf of the Light tool: which of the map's lights, whose it is, and its values over the day. */
import type { LightKind } from "../../bridge/index.ts";
import { CheckRow, Choice, Rows, SelectRow, TextButton, t } from "../../controls/index.ts";
import type { TerrainEditor } from "../terrain.svelte.ts";
import LightTimes from "./LightTimes.svelte";
import ShelfParts from "./ShelfParts.svelte";

let { editor }: { editor: TerrainEditor } = $props();

const { light } = $derived(editor);
const own = $derived(light.view?.own ?? false);

const kinds: { of: LightKind; name: string; title: string }[] = [
  { of: "terrain", name: t("terrain.light.terrain"), title: t("terrain.light.terrain.about") },
  { of: "units", name: t("terrain.light.units"), title: t("terrain.light.units.about") },
];
const stock = $derived(light.stock.map(({ name, tileset }) => ({ of: tileset, name })));
const lamps = $derived(
  light.lamps.map((_, lamp) => ({
    of: lamp,
    name: t("terrain.light.lampOf", { number: lamp + 1 }),
  })),
);
</script>

<ShelfParts>
  {#snippet settings()}
    <Choice label={t("terrain.light.which")} options={kinds} bind:value={light.kind} />
    <div class="flex flex-col gap-1">
      <CheckRow name={t("terrain.light.own")} on={own} onchange={(on) => light.turn(on)} />
      {#if light.view && !own}
        <p class="m-0 text-faint">{t("terrain.light.stockShows")}</p>
      {/if}
    </div>
    <Rows>
      {#if lamps.length > 1}
        <SelectRow
          label={t("terrain.light.lamp")}
          options={lamps}
          value={light.lamp}
          onpick={(lamp) => (light.lamp = lamp)}
        />
      {/if}
      <SelectRow
        label={t("terrain.light.startFrom")}
        options={stock}
        value={null}
        missing={t("terrain.light.pickStock")}
        onpick={(tileset) => light.start(tileset)}
      />
    </Rows>
    <div class="flex flex-wrap gap-1">
      <TextButton onclick={() => light.import()}>{t("terrain.light.import")}</TextButton>
      <TextButton onclick={() => light.export()}>{t("terrain.light.export")}</TextButton>
      <TextButton disabled={!own} title={t("terrain.light.copy.about")} onclick={light.copy}>
        {light.kind === "terrain" ? t("terrain.light.copyToUnits") : t("terrain.light.copyToTerrain")}
      </TextButton>
    </div>
  {/snippet}
  {#snippet picks()}
    <LightTimes {editor} />
  {/snippet}
</ShelfParts>
