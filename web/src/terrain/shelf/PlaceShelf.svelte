<script lang="ts">
/** The shelf of the Place tools: the kind of thing, whose it is and how it is to stand, and its type. */
import { untrack } from "svelte";
import { playerRules, type ThingKind, thingRules, toolRules } from "../../bridge/index.ts";
import {
  CheckRow,
  FilterBox,
  NumberRow,
  Row,
  Rows,
  Section,
  SelectRow,
  t,
} from "../../controls/index.ts";
import { type Listing, type ObjectLists } from "../../lists/index.ts";
import { choicesOf, objectKindOf, shapeLooks, thingLooks } from "../looks.ts";
import IconChoice from "../parts/IconChoice.svelte";
import PickGrid from "../parts/PickGrid.svelte";
import PlayerRow from "../parts/PlayerRow.svelte";
import SliderRow from "../parts/SliderRow.svelte";
import type { Scaling, Standing } from "../placing.ts";
import type { TerrainEditor } from "../terrain.svelte.ts";
import { listingOf, matching, randomThings } from "../types.ts";
import OverlapSwitch from "./OverlapSwitch.svelte";
import ShelfParts from "./ShelfParts.svelte";
import TypePicture from "./TypePicture.svelte";

let { editor, lists }: { editor: TerrainEditor; lists: ObjectLists } = $props();

const { tools, offers } = $derived(editor);
const { placing, standing, spread } = $derived(tools);
const { kind } = $derived(placing);
const objects = $derived(objectKindOf(kind));
const isDoodad = $derived(kind === "doodad" || kind === "destructable");
const variations = $derived(offers.placeType?.samples.length ?? 0);
/** Whether there is a way to face to set: a building has the one that World Editor gives it. */
const turns = $derived(kind !== "startLocation" && (offers.placeType?.fixedFacing ?? -1) < 0);

let filter = $state("");
const allTypes = $derived(
  objects ? [...(randomThings[kind] ?? []), ...(lists.shown(objects) ?? []).map(listingOf)] : [],
);
const types = $derived(matching(allTypes, filter));

const { typeId } = $derived(placing);

// One that was picked elsewhere, such as for more of what is on the map, shows whatever is typed in the filter.
$effect(() => {
  if (typeId && !untrack(() => types.some(({ key }) => key === typeId))) filter = "";
});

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

{#snippet model({ key, name }: Listing)}
  <TypePicture pictures={editor.typePictures} {kind} typeId={key} {name} />
{/snippet}

<ShelfParts>
  {#snippet settings()}
    <Section title={t("terrain.placeKind")} heading={false}>
      <!-- A start location has no types to pick again: once Esc lets go of it, its button does that. -->
      <IconChoice
        label={t("terrain.placeKind")}
        options={choicesOf(thingLooks)}
        value={kind === "startLocation" && !placing.typeId ? null : kind}
        onpick={useKind}
      />
    </Section>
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
          {#if turns}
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
    <OverlapSwitch {tools} />
  {/snippet}
  {#snippet picks()}
    {#if objects}
      <Section title={t("terrain.types")} heading={false} class="flex min-h-0 flex-1 flex-col">
        <FilterBox class="mb-1 w-full max-w-[320px] px-1.5" label={t("terrain.typeFilter")} bind:text={filter} />
        {#if lists.problem(objects)}
          <p class="m-0 text-warning">{lists.problem(objects)}</p>
        {:else if types.length === 0 && lists.shown(objects)}
          <p class="m-0 text-faint">{t("picker.none")}</p>
        {/if}
        <PickGrid
          label={thingLooks[kind].name}
          items={types}
          picked={typeId}
          onpick={(key) => tools.placeType(key)}
          size={isDoodad ? 60 : 42}
          picture={isDoodad ? model : undefined}
        />
      </Section>
    {/if}
  {/snippet}
</ShelfParts>
