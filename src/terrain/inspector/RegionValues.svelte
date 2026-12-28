<script lang="ts">
/** The values of the regions chosen on the map: of one all of them, of several those that all can share. */
import { type RegionMark, toolRules } from "../../bridge/index.ts";
import { hexText, icons, numberOf, type Tool, Toolbar, t } from "../../controls/index.ts";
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

const tools = $derived<Tool[]>([
  { name: t("terrain.lookAt"), icon: icons.target, run: editor.look },
  "line",
  { name: t("terrain.remove"), icon: icons.trash, run: marks.remove },
]);
</script>

<ValueSection
  title={region ? t("terrain.regionChosen") : t("terrain.regionsChosen", { count: regions.length })}
  folding={editor.folding}
  key="regions"
>
  <Toolbar label={t("terrain.actions")} {tools} class="px-1.5 py-1" />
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
</ValueSection>
