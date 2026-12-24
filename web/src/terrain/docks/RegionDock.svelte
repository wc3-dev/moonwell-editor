<script lang="ts">
/** The Regions tools: the map's regions by name, and the values of the one chosen. */
import { toolRules } from "../../bridge/index.ts";
import { ColorPicker, Popover, t } from "../../controls/index.ts";
import NumberRow from "../parts/NumberRow.svelte";
import PickList from "../parts/PickList.svelte";
import Row from "../parts/Row.svelte";
import Rows from "../parts/Rows.svelte";
import Section from "../parts/Section.svelte";
import SelectRow from "../parts/SelectRow.svelte";
import TextButton from "../parts/TextButton.svelte";
import TextRow from "../parts/TextRow.svelte";
import type { TerrainEditor } from "../terrain.svelte.ts";

let { editor }: { editor: TerrainEditor } = $props();

const { chosen, drawn, marks, offers } = $derived(editor);
const { region } = $derived(chosen);
const regions = $derived(drawn.scene?.regions ?? []);
const css = $derived(`#${(region?.color ?? 0).toString(16).padStart(6, "0")}`);

const edges = [
  { edge: "left", name: t("terrain.edge.left") },
  { edge: "bottom", name: t("terrain.edge.bottom") },
  { edge: "right", name: t("terrain.edge.right") },
  { edge: "top", name: t("terrain.edge.top") },
] as const;

const none = { of: "", name: t("terrain.none") };
const weathers = $derived([none, ...offers.weathers.map(({ id, name }) => ({ of: id, name }))]);
const sounds = $derived([none, ...offers.sounds.map((name) => ({ of: name, name }))]);

/** The button of the colour, while its picker is open. */
let coloring = $state.raw<HTMLElement | null>(null);

const choose = (number: string) => {
  chosen.mark = { kind: "region", number: Number(number) };
};
</script>

{#if region}
  <Section title={t("terrain.chosen")} heading={false} framed>
    <Rows>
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
      <Row label={t("terrain.color")}>
        <button
          type="button"
          class="block h-[18px] w-full rounded-ui border border-line hover:border-accent"
          style:background={css}
          title={css}
          aria-label={t("terrain.color")}
          aria-haspopup="dialog"
          aria-expanded={coloring !== null}
          onclick={({ currentTarget }) => (coloring = coloring ? null : currentTarget)}
        ></button>
      </Row>
      <SelectRow
        label={t("terrain.weather")}
        options={weathers}
        value={region.weather}
        onpick={(weather) => void marks.setRegion({ weather })}
      />
      <SelectRow
        label={t("terrain.sound")}
        options={sounds}
        value={region.sound}
        onpick={(sound) => void marks.setRegion({ sound })}
      />
    </Rows>
    <div class="mt-1.5 flex flex-wrap gap-1">
      <TextButton onclick={editor.look}>{t("terrain.lookAt")}</TextButton>
      <TextButton onclick={marks.remove}>{t("terrain.remove")}</TextButton>
    </div>
  </Section>
{/if}
<Section
  title={t("terrain.group.regions")}
  note={`${regions.length}`}
  class="flex min-h-0 flex-1 flex-col"
>
  <PickList
    label={t("terrain.group.regions")}
    items={regions.map(({ number, name }) => ({ key: `${number}`, name }))}
    picked={region ? `${region.number}` : ""}
    onpick={choose}
    onopen={editor.look}
  />
</Section>
{#if coloring && region}
  <Popover label={t("terrain.color")} anchor={coloring} onclose={() => (coloring = null)}>
    <ColorPicker
      color={css}
      action={t("terrain.setColor")}
      onpick={(picked) => {
        coloring = null;
        void marks.setRegion({ color: Number.parseInt(picked.slice(1), 16) });
      }}
    />
  </Popover>
{/if}
