<script lang="ts">
/** The Place tools: the kind of thing and its type, whose it is, and how it is to stand. */
import { playerRules, type ThingKind, thingRules, toolRules } from "../../bridge/index.ts";
import { t } from "../../controls/index.ts";
import type { ObjectLists } from "../../lists/index.ts";
import { choicesOf, objectKindOf, shapeLooks, thingLooks } from "../looks.ts";
import { boxLook } from "../parts/box.ts";
import CheckRow from "../parts/CheckRow.svelte";
import IconChoice from "../parts/IconChoice.svelte";
import NumberRow from "../parts/NumberRow.svelte";
import PickList from "../parts/PickList.svelte";
import PlayerRow from "../parts/PlayerRow.svelte";
import Row from "../parts/Row.svelte";
import Rows from "../parts/Rows.svelte";
import Section from "../parts/Section.svelte";
import SelectRow from "../parts/SelectRow.svelte";
import SliderRow from "../parts/SliderRow.svelte";
import type { Scaling, Standing } from "../placing.ts";
import type { TerrainEditor } from "../terrain.svelte.ts";
import { listingOf, matching, randomThings } from "../types.ts";
import ChosenThings from "./ChosenThings.svelte";

let { editor, lists }: { editor: TerrainEditor; lists: ObjectLists } = $props();

const { tools, offers } = $derived(editor);
const { placing, standing, spread } = $derived(tools);
const { kind } = $derived(placing);
const objects = $derived(objectKindOf(kind));
const isDoodad = $derived(kind === "doodad" || kind === "destructable");
const variations = $derived(offers.placeType?.samples.length ?? 0);

let filter = $state("");
const types = $derived(
  objects
    ? matching(
        [...(randomThings[kind] ?? []), ...(lists.shown(objects) ?? []).map(listingOf)],
        filter,
      )
    : [],
);

const scalings: { of: Scaling; name: string }[] = [
  { of: "all", name: t("terrain.scaling.all") },
  { of: "each", name: t("terrain.scaling.each") },
  { of: "width", name: t("terrain.scaling.width") },
  { of: "height", name: t("terrain.scaling.height") },
  { of: "set", name: t("terrain.scaling.set") },
];
const variationOptions = $derived([
  { of: null, name: t("terrain.byChance") },
  ...Array.from({ length: variations }, (_, at) => ({ of: at, name: `${at + 1}` })),
]);

const stand = (change: Partial<Standing>) => {
  tools.standing = { ...standing, ...change };
};

function useKind(kind: ThingKind): void {
  filter = "";
  tools.placeKind(kind);
}
</script>

<Section title={t("terrain.placeKind")} heading={false}>
  <IconChoice
    label={t("terrain.placeKind")}
    options={choicesOf(thingLooks)}
    value={kind}
    onpick={useKind}
  />
</Section>
<ChosenThings {editor} />
{#if kind !== "item"}
  <Section title={t("terrain.standing")} heading={false}>
    <Rows>
      {#if kind === "unit" || kind === "startLocation"}
        <PlayerRow
          players={kind === "unit"
            ? offers.players
            : offers.players.filter(({ number }) => number < playerRules.neutralHostile)}
          value={placing.owner}
          onpick={(owner) => (tools.placing = { ...placing, owner })}
        />
      {/if}
      {#if kind !== "startLocation"}
        <NumberRow
          label={t("terrain.facing")}
          value={standing.facing}
          step={15}
          disabled={standing.randomFacing}
          onset={(facing) => stand({ facing: ((facing % 360) + 360) % 360 })}
        />
        <Row label="">
          <CheckRow
            name={t("terrain.byChance")}
            on={standing.randomFacing}
            onchange={(randomFacing) => stand({ randomFacing })}
          />
        </Row>
      {/if}
      {#if isDoodad}
        <SelectRow
          label={t("terrain.scale")}
          options={scalings}
          value={standing.scaling}
          onpick={(scaling) => stand({ scaling })}
        />
        {#if standing.scaling !== "all" && standing.scaling !== "each"}
          <NumberRow
            label={t("terrain.scaleSet")}
            value={standing.scale}
            least={thingRules.leastScale}
            most={thingRules.mostScale}
            step={0.05}
            onset={(scale) => stand({ scale })}
          />
        {/if}
        {#if variations > 1}
          <SelectRow
            label={t("terrain.variation")}
            options={variationOptions}
            value={standing.variation}
            onpick={(variation) => stand({ variation })}
          />
        {/if}
        <SliderRow
          label={t("terrain.brush")}
          least={1}
          most={toolRules.largestBrush}
          bind:value={() => spread.size, (size) => (tools.spread = { ...spread, size })}
        >
          <IconChoice
            label={t("terrain.shape")}
            options={choicesOf(shapeLooks)}
            value={spread.shape}
            onpick={(shape) => (tools.spread = { ...spread, shape })}
            disabled={spread.size === 1}
            small
          />
        </SliderRow>
      {/if}
    </Rows>
  </Section>
{/if}
{#if objects}
  <Section title={t("terrain.types")} class="flex min-h-0 flex-1 flex-col">
    <input
      class="mb-1 w-full px-1.5 {boxLook()}"
      placeholder={t("terrain.typeFilter")}
      aria-label={t("terrain.typeFilter")}
      spellcheck="false"
      bind:value={filter}
    />
    {#if lists.problem(objects)}
      <p class="m-0 text-warning">{lists.problem(objects)}</p>
    {:else if types.length === 0 && lists.shown(objects)}
      <p class="m-0 text-faint">{t("picker.none")}</p>
    {/if}
    <PickList
      label={thingLooks[kind].name}
      items={types}
      picked={placing.typeId}
      onpick={(typeId) => tools.placeType(typeId)}
      color={thingLooks[kind].color}
    />
  </Section>
{/if}
