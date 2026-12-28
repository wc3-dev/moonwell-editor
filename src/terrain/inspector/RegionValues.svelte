<script lang="ts">
/** The values of the regions chosen on the map: of one all of them, of several those that all can share. */
import { type RegionMark, toolRules } from "../../bridge/index.ts";
import {
  ColorPicker,
  hexText,
  icons,
  NumberRow,
  numberOf,
  Popover,
  Row,
  Rows,
  Section,
  SelectRow,
  TextRow,
  type Tool,
  Toolbar,
  t,
} from "../../controls/index.ts";
import type { TerrainEditor } from "../terrain.svelte.ts";
import { firstValue } from "./firstValue.ts";

type Props = { editor: TerrainEditor; regions: readonly RegionMark[] };

let { editor, regions }: Props = $props();

const { marks, offers } = $derived(editor);
/** The one region; null for several. */
const region = $derived(regions.length === 1 ? (regions[0] ?? null) : null);
const colors = $derived(new Set(regions.map(({ color }) => hexText(color))));
const css = $derived([...colors][0] ?? "");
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

/** The button of the colour, while its picker is open. */
let coloring = $state.raw<HTMLElement | null>(null);
</script>

<Section title={region ? t("terrain.regionChosen") : t("terrain.regionsChosen", { count: regions.length })}>
  <Toolbar label={t("terrain.actions")} {tools} class="mb-2" />
  <div {@attach firstValue(editor)}><Rows>
    {#if region}
      {#key region.number}
        <TextRow label={t("terrain.name")} value={region.name} onset={(name) => marks.setRegion({ name })} />
        {#each edges as { edge, name } (edge)}
          <NumberRow
            label={name}
            value={region[edge]}
            step={toolRules.regionGrid}
            onset={(to) => marks.setRegion({ [edge]: to })}
          />
        {/each}
      {/key}
    {/if}
    <Row label={t("terrain.color")}>
      <button
        type="button"
        class="block h-[18px] w-full rounded-ui border border-line hover:border-accent"
        style:background={colors.size > 1 ? `linear-gradient(to right, ${[...colors].join(", ")})` : css}
        title={[...colors].join(", ")}
        aria-label={t("terrain.color")}
        aria-haspopup="dialog"
        aria-expanded={coloring !== null}
        onclick={({ currentTarget }) => (coloring = coloring ? null : currentTarget)}
      ></button>
    </Row>
    <SelectRow
      label={t("terrain.weather")}
      options={weathers}
      value={shared("weather")}
      missing={shared("weather") ?? t("terrain.regionsDiffer")}
      onpick={(weather) => set({ weather })}
    />
    <SelectRow
      label={t("terrain.sound")}
      options={sounds}
      value={shared("sound")}
      missing={shared("sound") ?? t("terrain.regionsDiffer")}
      onpick={(sound) => set({ sound })}
    />
  </Rows></div>
</Section>
{#if coloring}
  <Popover label={t("terrain.color")} anchor={coloring} onclose={() => (coloring = null)}>
    <ColorPicker
      color={css}
      action={t("terrain.setColor")}
      onpick={(picked) => {
        coloring = null;
        set({ color: numberOf(picked) });
      }}
    />
  </Popover>
{/if}
