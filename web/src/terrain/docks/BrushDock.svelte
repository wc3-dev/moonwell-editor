<script lang="ts">
/** The tools that work with a brush: which one, the brush, and the cliff type and the tile that they give. */
import { toolRules } from "../../bridge/index.ts";
import { t } from "../../controls/index.ts";
import { type BrushGroup, groundTools, groupTools } from "../groundTools.ts";
import { choicesOf, shapeLooks, toolLooks } from "../looks.ts";
import CheckRow from "../parts/CheckRow.svelte";
import IconChoice from "../parts/IconChoice.svelte";
import Row from "../parts/Row.svelte";
import Rows from "../parts/Rows.svelte";
import Section from "../parts/Section.svelte";
import SliderRow from "../parts/SliderRow.svelte";
import type { TerrainEditor } from "../terrain.svelte.ts";
import Cliffs from "./Cliffs.svelte";
import Tiles from "./Tiles.svelte";

let { editor, group }: { editor: TerrainEditor; group: BrushGroup } = $props();

const { tools } = $derived(editor);
const { tool } = $derived(tools);
const facts = $derived(tool ? groundTools[tool] : {});
</script>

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
        label={t("terrain.strength")}
        least={8}
        most={128}
        step={8}
        disabled={!facts.strength}
        bind:value={tools.strength}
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
{#if group === "cliffs" && tool !== "ramp"}
  <Cliffs {editor} />
{/if}
{#if tools.paints}
  <Tiles {editor} />
{/if}
