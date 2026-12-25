<script lang="ts">
/** Where things stand, whose they are, how large they are, and how much life they have. */
import {
  type PlacedThing,
  playerRules,
  type ThingProperties,
  thingRules,
} from "../../bridge/index.ts";
import { t } from "../../controls/index.ts";
import type { ObjectLists } from "../../lists/index.ts";
import type { Offers } from "../offers.svelte.ts";
import CheckRow from "../parts/CheckRow.svelte";
import NumberRow from "../parts/NumberRow.svelte";
import PlayerRow from "../parts/PlayerRow.svelte";
import Row from "../parts/Row.svelte";
import Rows from "../parts/Rows.svelte";
import SelectRow from "../parts/SelectRow.svelte";
import type { Properties } from "./properties.svelte.ts";

type Props = {
  properties: Properties;
  now: ThingProperties;
  offers: Offers;
  lists: ObjectLists;
  /** All that is placed on the map, by its number. */
  things: ReadonlyMap<number, PlacedThing>;
};

let { properties, now, offers, lists, things }: Props = $props();

const { set, several } = $derived(properties);
const { kind } = $derived(now);
const { goldMine, leastScale, mostScale } = thingRules;
/** The file has gold for every unit, but only a mine gives it. */
const isMine = $derived(
  now.typeId === goldMine || lists.find("unit", now.typeId)?.baseId === goldMine,
);

/** The players it can belong to: a start location to one who has no other, and to no neutral one. */
const players = $derived.by(() => {
  if (kind !== "startLocation") return offers.players;
  const others = [...things.values()].filter(
    (each) => each.kind === "startLocation" && each.number !== now.number,
  );
  const taken = new Set(others.map(({ owner }) => owner));
  return offers.players.filter(
    ({ number }) => number < playerRules.neutralHostile && !taken.has(number),
  );
});

const scales = [
  { value: "scaleX", name: t("terrain.prop.scaleX") },
  { value: "scaleY", name: t("terrain.prop.scaleY") },
  { value: "scaleZ", name: t("terrain.prop.scaleZ") },
] as const;

/** What the acquisition is when it is no range. */
const [asItsType, camp] = [-1, -2];
const acquisitions = [
  { of: asItsType, name: t("terrain.prop.acquisitionNormal") },
  { of: camp, name: t("terrain.prop.acquisitionCamp") },
  { of: 0, name: t("terrain.prop.acquisitionSet") },
];
</script>

<div class="grid grid-cols-2 items-start gap-x-5">
  <Rows wide>
    {#if !several}
      <NumberRow label={t("terrain.prop.x")} value={now.x} step={32} onset={(x) => set({ x })} />
      <NumberRow label={t("terrain.prop.y")} value={now.y} step={32} onset={(y) => set({ y })} />
    {/if}
    {#if kind !== "startLocation"}
      <NumberRow
        label={t("terrain.facing")}
        value={now.facing}
        step={15}
        onset={(facing) => set({ facing })}
      />
    {/if}
    {#if kind === "unit" || kind === "startLocation"}
      <PlayerRow {players} value={now.owner} onpick={(owner) => set({ owner })} />
    {/if}
    {#if properties.isUnit}
      <PlayerRow
        label={t("terrain.prop.color")}
        players={offers.players}
        value={now.color}
        none={t("terrain.prop.ownersColor")}
        onpick={(color) => set({ color })}
      />
    {/if}
    {#if properties.isDoodad}
      <Row label="">
        <CheckRow
          name={t("terrain.prop.fixedHeight")}
          on={now.fixedHeight}
          onchange={(fixedHeight) => set({ fixedHeight })}
        />
      </Row>
      <NumberRow
        label={t("terrain.prop.z")}
        value={now.z}
        step={16}
        disabled={!now.fixedHeight}
        onset={(z) => set({ z, fixedHeight: true })}
      />
      {#if now.variations > 1}
        <SelectRow
          label={t("terrain.variation")}
          options={Array.from({ length: now.variations }, (_, at) => ({ of: at, name: `${at + 1}` }))}
          value={now.variation}
          onpick={(variation) => set({ variation })}
        />
      {/if}
    {/if}
  </Rows>
  <Rows wide>
    {#if properties.isDoodad}
      {#each scales as { value, name } (value)}
        <NumberRow
          label={name}
          value={now[value]}
          least={leastScale}
          most={mostScale}
          step={0.05}
          onset={(scale) => set({ [value]: scale })}
        />
      {/each}
    {/if}
    {#if kind === "destructable"}
      <NumberRow
        label={t("terrain.prop.life")}
        value={now.life}
        least={0}
        most={100}
        whole
        onset={(life) => set({ life })}
      />
    {/if}
    {#if properties.isUnit}
      <NumberRow
        label={t("terrain.prop.life")}
        value={now.health}
        least={1}
        most={100}
        whole
        empty={-1}
        placeholder={t("terrain.prop.itsTypes")}
        onset={(health) => set({ health })}
      />
      <NumberRow
        label={t("terrain.prop.mana")}
        value={now.mana}
        least={1}
        whole
        empty={-1}
        placeholder={t("terrain.prop.itsTypes")}
        onset={(mana) => set({ mana })}
      />
      <SelectRow
        label={t("terrain.prop.acquisition")}
        options={acquisitions}
        value={Math.min(now.acquisition, 0)}
        onpick={(kind) => set({ acquisition: kind === 0 ? 500 : kind })}
      />
      {#if now.acquisition >= 0}
        <NumberRow
          label={t("terrain.prop.range")}
          value={now.acquisition}
          least={0}
          step={50}
          onset={(acquisition) => set({ acquisition })}
        />
      {/if}
      {#if isMine}
        <NumberRow
          label={t("terrain.prop.gold")}
          value={now.gold}
          least={0}
          step={500}
          whole
          onset={(gold) => set({ gold })}
        />
      {/if}
    {/if}
  </Rows>
</div>
