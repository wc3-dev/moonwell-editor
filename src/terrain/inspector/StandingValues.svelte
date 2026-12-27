<script lang="ts">
/** Whose the things chosen are, where they stand, how large they are, and how much life they have. */
import { type PlacedThing, playerRules, thingRules } from "../../bridge/index.ts";
import { CheckRow, NumberInput, Row, Rows, SelectRow, t } from "../../controls/index.ts";
import { keepsToGrid } from "../limits.ts";
import PlayerRow from "../parts/PlayerRow.svelte";
import type { TerrainEditor } from "../terrain.svelte.ts";
import type { ChosenValues } from "./chosenValues.svelte.ts";
import Refused from "./Refused.svelte";
import ValueInput from "./ValueInput.svelte";
import ValueRow from "./ValueRow.svelte";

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
  if (now?.kind !== "startLocation" || values.has("facing")) return offers.players;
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
const variation = $derived(values.one("variation"));
const waygate = $derived(values.one("waygate"));
/** What stands where they differ. */
const differing = t("terrain.prop.several");
</script>

<Rows>
  {#if values.has("owner")}
    <PlayerRow {players} value={values.one("owner")} onpick={(owner) => set({ owner })} />
    <Refused {values} of={["owner"]} />
  {/if}
  {#if values.has("color")}
    <PlayerRow
      label={t("terrain.prop.color")}
      players={offers.players}
      value={values.one("color")}
      none={t("terrain.prop.ownersColor")}
      onpick={(color) => set({ color })}
    />
    <Refused {values} of={["color"]} />
  {/if}
  {#if values.has("facing")}
    <ValueRow {values} of="facing" label={t("terrain.facing")} step={15} />
  {/if}
  {#if !several}
    <Row label={t("terrain.prop.position")}>
      <div class="grid grid-cols-2 gap-1">
        <ValueInput {values} of="x" label={t("terrain.prop.x")} {step} />
        <ValueInput {values} of="y" label={t("terrain.prop.y")} {step} />
      </div>
    </Row>
    <Refused {values} of={["x", "y"]} />
  {/if}
  {#if values.has("scaleX")}
    <Row label={t("terrain.scale")}>
      <NumberInput
        label={t("terrain.scale")}
        value={scale}
        least={leastScale}
        most={mostScale}
        step={0.05}
        placeholder={differing}
        onset={(to) => set({ scaleX: to, scaleY: to, scaleZ: to })}
      />
    </Row>
    <Row label={t("terrain.prop.scales")}>
      <div class="grid grid-cols-3 gap-1">
        {#each scales as { of, name } (of)}
          <ValueInput {values} {of} narrow label={name} least={leastScale} most={mostScale} step={0.05} />
        {/each}
      </div>
    </Row>
    <Refused {values} of={["scaleX", "scaleY", "scaleZ"]} />
  {/if}
  {#if values.oneType && values.has("variation") && now}
    <SelectRow
      label={t("terrain.variation")}
      options={Array.from({ length: now.variations }, (_, at) => ({ of: at, name: `${at + 1}` }))}
      value={variation}
      missing={variation === null ? differing : `${variation + 1}`}
      onpick={(variation) => set({ variation })}
    />
    <Refused {values} of={["variation"]} />
  {/if}
  {#if values.has("fixedHeight")}
    <Row label={t("terrain.prop.z")}>
      <div class="flex items-center gap-2">
        <div class="min-w-0 flex-1">
          <!-- One that is given a height keeps it. -->
          <ValueInput {values} of="z" label={t("terrain.prop.z")} step={16} />
        </div>
        <CheckRow
          name={t("terrain.prop.fixedHeight")}
          on={values.one("fixedHeight")}
          onchange={(fixedHeight) => set({ fixedHeight })}
        />
      </div>
    </Row>
    <Refused {values} of={["z", "fixedHeight"]} />
  {/if}
  {#if values.has("life")}
    <ValueRow {values} of="life" label={t("terrain.prop.life")} least={0} most={100} whole />
  {/if}
  {#if values.has("health")}
    <ValueRow
      {values}
      of="health"
      label={t("terrain.prop.life")}
      least={1}
      most={100}
      whole
      empty={-1}
      placeholder={t("terrain.prop.itsTypes")}
    />
    <ValueRow
      {values}
      of="mana"
      label={t("terrain.prop.mana")}
      least={1}
      whole
      empty={-1}
      placeholder={t("terrain.prop.itsTypes")}
    />
    <SelectRow
      label={t("terrain.prop.acquisition")}
      options={acquisitions}
      value={acquisition === null ? null : Math.min(acquisition, 0)}
      missing={differing}
      onpick={(kind) => set({ acquisition: kind === 0 ? 500 : kind })}
    />
    {#if acquisition !== null && acquisition >= 0}
      <ValueRow {values} of="acquisition" label={t("terrain.prop.range")} least={0} step={50} />
    {:else}
      <Refused {values} of={["acquisition"]} />
    {/if}
  {/if}
  {#if values.has("gold")}
    <ValueRow {values} of="gold" label={t("terrain.prop.gold")} least={0} step={500} whole />
  {/if}
  {#if values.has("waygate")}
    <SelectRow
      label={t("terrain.prop.waygate")}
      options={waygates}
      value={waygate}
      missing={waygate === null ? differing : t("terrain.prop.waygateGone")}
      onpick={(waygate) => set({ waygate })}
    />
    <Refused {values} of={["waygate"]} />
  {/if}
</Rows>
