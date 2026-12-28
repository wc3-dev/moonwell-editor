<script lang="ts">
/** The values of the regions chosen on the map: of one all of them, of several those that all can share. */
import { type RegionMark, toolRules } from "../../bridge/index.ts";
import { hexText, numberOf, TextButton, t } from "../../controls/index.ts";
import {
  ColorValue,
  NumberValue,
  SelectValue,
  TextValue,
  ValueSection,
} from "../../values/index.ts";
import type { TerrainEditor } from "../terrain.svelte.ts";
import { firstValue } from "./firstValue.ts";

type Props = { editor: TerrainEditor; regions: readonly RegionMark[] };

let { editor, regions }: Props = $props();

const { marks, offers } = $derived(editor);
/** The one region; null for several. */
const region = $derived(regions.length === 1 ? (regions[0] ?? null) : null);
const colors = $derived([...new Set(regions.map(({ color }) => hexText(color)))]);
/** What all of them have; null when they differ. */
const shared = (of: "weather" | "sound"): string | null => {
  const [first, ...rest] = new Set(regions.map((each) => each[of]));
  return first === undefined || rest.length > 0 ? null : first;
};
/** With one region this is the same undo as its other values. */
const set = (values: { color?: number; weather?: string; sound?: string }): void =>
  void (region ? marks.setRegion(values) : marks.setRegions(values));

const edges = [
  { edge: "left", name: t("terrain.edge.left") },
  { edge: "bottom", name: t("terrain.edge.bottom") },
  { edge: "right", name: t("terrain.edge.right") },
  { edge: "top", name: t("terrain.edge.top") },
] as const;

const none = { of: "", name: t("terrain.none") };
const weathers = $derived([none, ...offers.weathers.map(({ id, name }) => ({ of: id, name }))]);
const sounds = $derived([none, ...offers.sounds.map((name) => ({ of: name, name }))]);
</script>

<ValueSection
  title={region ? t("terrain.regionChosen") : t("terrain.regionsChosen", { count: regions.length })}
  folding={editor.folding}
  key="regions"
>
  <div {@attach firstValue(editor)}>
    {#if region}
      {#key region.number}
        <TextValue label={t("terrain.name")} value={region.name} onset={(name) => marks.setRegion({ name })} />
        {#each edges as { edge, name } (edge)}
          <NumberValue
            label={name}
            value={region[edge]}
            step={toolRules.regionGrid}
            onset={(to) => marks.setRegion({ [edge]: to })}
          />
        {/each}
      {/key}
    {/if}
    <ColorValue
      label={t("terrain.color")}
      {colors}
      onpick={(picked) => set({ color: numberOf(picked) })}
    />
    <SelectValue
      label={t("terrain.weather")}
      options={weathers}
      value={shared("weather")}
      missing={shared("weather") ?? t("terrain.regionsDiffer")}
      onpick={(weather) => set({ weather })}
    />
    <SelectValue
      label={t("terrain.sound")}
      options={sounds}
      value={shared("sound")}
      missing={shared("sound") ?? t("terrain.regionsDiffer")}
      onpick={(sound) => set({ sound })}
    />
  </div>
  <div class="flex flex-wrap gap-1 px-2 py-1.5">
    <TextButton onclick={editor.look}>{t("terrain.lookAt")}</TextButton>
    <TextButton onclick={marks.remove}>{t("terrain.remove")}</TextButton>
  </div>
</ValueSection>
