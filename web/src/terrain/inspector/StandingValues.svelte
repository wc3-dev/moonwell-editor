<script lang="ts">
/** Whose the things chosen are, where they stand, how large they are, and how much life they have. */
import { type PlacedThing, playerRules, thingRules } from "../../bridge/index.ts";
import { t } from "../../controls/index.ts";
import { NumberValue, SelectValue, SwitchValue, ValueRow } from "../../values/index.ts";
import { keepsToGrid } from "../limits.ts";
import PlayerRow from "../parts/PlayerRow.svelte";
import type { TerrainEditor } from "../terrain.svelte.ts";
import type { ChosenValues } from "./chosenValues.svelte.ts";
import ThingNumber from "./ThingNumber.svelte";
import ThingNumberBox from "./ThingNumberBox.svelte";

type Props = {
  editor: TerrainEditor;
  values: ChosenValues;
  things: readonly PlacedThing[];
};

let { editor, values, things }: Props = $props();

const { drawn, offers } = $derived(editor);
const { now, set, several } = $derived(values);
const { grid, leastScale, mostScale } = thingRules;

/** How far the arrows beside a place go: what keeps to the grid would go back to where it was from half a step of that. */
const step = $derived(things.some(keepsToGrid) ? grid : 32);

/** The players they can belong to: a start location to one who has no other, and to no neutral one. */
const players = $derived.by(() => {
  if (now?.kind !== "startLocation" || things.some(({ kind }) => kind === "unit")) {
    return offers.players;
  }
  const others = [...drawn.things.values()].filter(
    (each) => each.kind === "startLocation" && each.number !== now.number,
  );
  const taken = new Set(others.map(({ owner }) => owner));
  return offers.players.filter(
    ({ number }) => number < playerRules.neutralHostile && !taken.has(number),
  );
});

const regions = $derived(drawn.scene?.regions ?? []);
const waygates = $derived([
  { of: -1, name: t("terrain.prop.waygateNone") },
  ...regions.map(({ creation, name }) => ({ of: creation, name })),
]);

const scales = [
  { of: "scaleX", name: t("terrain.prop.scaleX") },
  { of: "scaleY", name: t("terrain.prop.scaleY") },
  { of: "scaleZ", name: t("terrain.prop.scaleZ") },
] as const;
/** The size when it is the same each way, for all of them. */
const scale = $derived.by(() => {
  const [first = null, ...others] = scales.map(({ of }) => values.one(of));
  return others.every((other) => other === first) ? first : null;
});

/** What the acquisition is when it is no range. */
const [asItsType, camp] = [-1, -2];
const acquisitions = [
  { of: asItsType, name: t("terrain.prop.acquisitionNormal") },
  { of: camp, name: t("terrain.prop.acquisitionCamp") },
  { of: 0, name: t("terrain.prop.acquisitionSet") },
];
const acquisition = $derived(values.one("acquisition"));
const isRange = $derived(acquisition !== null && acquisition >= 0);
const variation = $derived(values.one("variation"));
const waygate = $derived(values.one("waygate"));
/** A unit's life and a destructible's are two values, so both show when both are chosen. */
const lives = $derived(values.has("life") && values.has("health"));
/** What stands where they differ. */
const differing = t("terrain.prop.several");
</script>

{#if values.has("owner")}
  <PlayerRow
    {players}
    value={values.one("owner")}
    problem={values.refusal("owner")}
    onpick={(owner) => set({ owner })}
  />
{/if}
{#if values.has("color")}
  <PlayerRow
    label={t("terrain.prop.color")}
    players={offers.players}
    value={values.one("color")}
    none={t("terrain.prop.ownersColor")}
    problem={values.refusal("color")}
    onpick={(color) => set({ color })}
  />
{/if}
{#if values.has("facing")}
  <ThingNumber {values} of="facing" label={t("terrain.facing")} step={15} />
{/if}
{#if !several}
  <ValueRow label={t("terrain.prop.position")} problem={values.refusal("x", "y")}>
    <span class="flex min-w-0 flex-wrap gap-1">
      <ThingNumberBox {values} of="x" label={t("terrain.prop.x")} {step} />
      <ThingNumberBox {values} of="y" label={t("terrain.prop.y")} {step} />
    </span>
  </ValueRow>
{/if}
{#if values.has("scaleX")}
  <NumberValue
    label={t("terrain.scale")}
    value={scale}
    least={leastScale}
    most={mostScale}
    step={0.05}
    placeholder={differing}
    onset={(to) => set({ scaleX: to, scaleY: to, scaleZ: to })}
  />
  <ValueRow
    label={t("terrain.prop.scales")}
    inset
    problem={values.refusal("scaleX", "scaleY", "scaleZ")}
  >
    <span class="flex min-w-0 flex-wrap gap-1">
      {#each scales as { of, name } (of)}
        <ThingNumberBox {values} {of} narrow label={name} least={leastScale} most={mostScale} step={0.05} />
      {/each}
    </span>
  </ValueRow>
{/if}
{#if values.oneType && values.has("variation") && now}
  <SelectValue
    label={t("terrain.variation")}
    options={Array.from({ length: now.variations }, (_, at) => ({ of: at, name: `${at + 1}` }))}
    value={variation}
    missing={variation === null ? differing : `${variation + 1}`}
    problem={values.refusal("variation")}
    onpick={(variation) => set({ variation })}
  />
{/if}
{#if values.has("fixedHeight")}
  <!-- One that is given a height keeps it. -->
  <ThingNumber {values} of="z" label={t("terrain.prop.z")} step={16} />
  <SwitchValue
    label={t("terrain.prop.fixedHeight")}
    inset
    on={values.one("fixedHeight")}
    mixed={differing}
    problem={values.refusal("fixedHeight")}
    onset={(fixedHeight) => set({ fixedHeight })}
  />
{/if}
{#if values.has("life")}
  <ThingNumber
    {values}
    of="life"
    label={t(lives ? "terrain.prop.lifeOfDestructibles" : "terrain.prop.life")}
    least={0}
    most={100}
    whole
  />
{/if}
{#if values.has("health")}
  <ThingNumber
    {values}
    of="health"
    label={t(lives ? "terrain.prop.lifeOfUnits" : "terrain.prop.life")}
    least={1}
    most={100}
    whole
    empty={-1}
    placeholder={t("terrain.prop.itsTypes")}
  />
  <ThingNumber
    {values}
    of="mana"
    label={t("terrain.prop.mana")}
    least={1}
    whole
    empty={-1}
    placeholder={t("terrain.prop.itsTypes")}
  />
  <SelectValue
    label={t("terrain.prop.acquisition")}
    options={acquisitions}
    value={acquisition === null ? null : Math.min(acquisition, 0)}
    missing={differing}
    problem={isRange ? "" : values.refusal("acquisition")}
    onpick={(kind) => set({ acquisition: kind === 0 ? 500 : kind })}
  />
  {#if isRange}
    <ThingNumber {values} of="acquisition" label={t("terrain.prop.range")} inset least={0} step={50} />
  {/if}
{/if}
{#if values.has("gold")}
  <ThingNumber {values} of="gold" label={t("terrain.prop.gold")} least={0} step={500} whole />
{/if}
{#if values.has("waygate")}
  <SelectValue
    label={t("terrain.prop.waygate")}
    options={waygates}
    value={waygate}
    missing={waygate === null ? differing : t("terrain.prop.waygateGone")}
    problem={values.refusal("waygate")}
    onpick={(waygate) => set({ waygate })}
  />
{/if}
