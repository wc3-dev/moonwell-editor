<script lang="ts">
/** The shelf of the tools that work with a brush: which one, the brush, and the cliff type and the tile that they give. */
import { toolRules } from "../../bridge/index.ts";
import { CheckRow, Row, Rows, Section, t } from "../../controls/index.ts";
import { type BrushGroup, groundTools, groupTools } from "../groundTools.ts";
import { choicesOf, shapeLooks, toolLooks } from "../looks.ts";
import IconChoice from "../parts/IconChoice.svelte";
import SliderRow from "../parts/SliderRow.svelte";
import type { TerrainEditor } from "../terrain.svelte.ts";
import Cliffs from "./Cliffs.svelte";
import ShelfParts from "./ShelfParts.svelte";
import Tiles from "./Tiles.svelte";

let { editor, group }: { editor: TerrainEditor; group: BrushGroup } = $props();

const { tools } = $derived(editor);
const { tool } = $derived(tools);
const facts = $derived(tool ? groundTools[tool] : {});
</script>

<ShelfParts>
  {#snippet settings()}
    <Section title={t("terrain.tool")} note={tool ? toolLooks[tool].name : ""}>
      <IconChoice
        label={t("terrain.tool")}
        options={choicesOf(toolLooks, groupTools[group])}
        value={tool}
        onpick={(picked) => tools.take(picked)}
      />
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
            least={25}
            most={400}
            step={25}
            disabled={!facts.strength}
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
