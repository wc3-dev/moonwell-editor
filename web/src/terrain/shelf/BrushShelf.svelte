<script lang="ts">
/** The shelf of the tools that work with a brush: which one, and whether it does the opposite, the brush, and the cliff type and the tile that they give. */
import { toolRules } from "../../bridge/index.ts";
import { CheckRow, Row, Rows, Section, t } from "../../controls/index.ts";
import { type BrushGroup, groundTools } from "../groundTools.ts";
import { choicesOf, offeredTools, shapeLooks, toolLooks } from "../looks.ts";
import IconChoice from "../parts/IconChoice.svelte";
import SliderRow from "../parts/SliderRow.svelte";
import type { TerrainEditor } from "../terrain.svelte.ts";
import { strengths } from "../tools.svelte.ts";
import Cliffs from "./Cliffs.svelte";
import ShelfParts from "./ShelfParts.svelte";
import Tiles from "./Tiles.svelte";

let { editor, group }: { editor: TerrainEditor; group: BrushGroup } = $props();

const { tools } = $derived(editor);
const { offered, tool } = $derived(tools);
const facts = $derived(tool ? groundTools[tool] : {});
/** What it does when it is turned round, whether it is or not. */
const opposite = $derived(offered && groundTools[offered].opposite);
</script>

<ShelfParts>
  {#snippet settings()}
    <Section title={t("terrain.tool")} note={tool ? toolLooks[tool].name : ""}>
      <IconChoice
        label={t("terrain.tool")}
        options={offeredTools(group, tools)}
        value={offered}
        onpick={(picked) => tools.take(picked)}
      />
      {#if opposite}
        <div class="mt-1.5">
          <CheckRow name={toolLooks[opposite].name} on={tools.turned} onchange={(on) => (tools.turned = on)} />
        </div>
      {/if}
    </Section>
    <Section title={t("terrain.brush")}>
      <Rows>
        <Row label={t("terrain.shape")}>
          <IconChoice
            label={t("terrain.shape")}
            options={choicesOf(shapeLooks)}
            value={tools.shape}
            onpick={(shape) => (tools.shape = shape)}
            small
          />
        </Row>
        <SliderRow label={t("terrain.size")} least={1} most={toolRules.largestBrush} bind:value={tools.size} />
        {#if group === "ground"}
          <SliderRow
            label={t("terrain.strengthPercent")}
            least={strengths.least * 100}
            most={strengths.most * 100}
            step={strengths.step * 100}
            disabled={!tools.hasStrength}
            bind:value={() => tools.strength * 100, (percent) => (tools.strength = percent / 100)}
          />
        {/if}
      </Rows>
      <div class="mt-1.5 flex flex-col gap-1">
        {#if facts.tile}
          <CheckRow name={t("terrain.alsoTile")} on={tools.alsoTile} onchange={(on) => (tools.alsoTile = on)} />
        {/if}
        {#if group === "cliffs" && tool !== "ramp"}
          <CheckRow name={t("terrain.keepWater")} on={tools.keepWater} onchange={(on) => (tools.keepWater = on)} />
        {/if}
      </div>
    </Section>
  {/snippet}
  {#snippet picks()}
    {#if group === "cliffs" && tool !== "ramp"}
      <Cliffs {editor} />
    {/if}
    {#if tools.paints}
      <Tiles {editor} />
    {/if}
    {#if !tools.paints && (group !== "cliffs" || tool === "ramp")}
      <p class="m-0 text-faint">{t("terrain.nothingToPick")}</p>
    {/if}
  {/snippet}
</ShelfParts>
