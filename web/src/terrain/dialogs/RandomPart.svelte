<script lang="ts">
/** What a thing that is picked by chance turns into when the game starts. */
import {
  type PickFrom,
  type RandomGroup,
  type RandomPick,
  type ThingProperties,
  thingRules,
} from "../../bridge/index.ts";
import { t } from "../../controls/index.ts";
import type { ObjectLists } from "../../lists/index.ts";
import { positionNames } from "../looks.ts";
import Rows from "../parts/Rows.svelte";
import Section from "../parts/Section.svelte";
import SelectRow from "../parts/SelectRow.svelte";
import { itemClasses, mostItemLevel } from "../types.ts";
import Chances from "./Chances.svelte";
import type { Properties } from "./properties.svelte.ts";

type Props = {
  properties: Properties;
  now: ThingProperties;
  random: RandomPick;
  lists: ObjectLists;
  /** The map's random groups. */
  groups: readonly RandomGroup[];
};

let { properties, now, random, lists, groups }: Props = $props();

const isItem = $derived(now.kind === "item");
// Buildings have no level to pick them by.
const isBuilding = $derived(now.typeId === thingRules.randomBuilding);
const [first] = $derived(groups);
const from = $derived<{ of: PickFrom; name: string }[]>([
  { of: "any", name: isBuilding ? t("terrain.prop.anyBuilding") : t("terrain.prop.randomAny") },
  ...(first ? [{ of: "group" as const, name: t("terrain.prop.randomGroup") }] : []),
  { of: "list", name: t("terrain.prop.randomList") },
]);
const levels = $derived([
  { of: -1, name: t("terrain.prop.anyLevel") },
  ...Array.from({ length: (isItem ? mostItemLevel : 10) + 1 }, (_, level) => ({
    of: level,
    name: `${level}`,
  })),
]);
/** The core cannot keep a placed one of class Miscellaneous. */
const classes = itemClasses
  .filter(({ letter }) => letter !== "o")
  .map(({ number, name }) => ({ of: number, name }));
const positions = $derived(
  groups
    .find(({ number }) => number === random.group)
    ?.positions.map((held, at) => ({ of: at, name: `${at + 1} · ${positionNames[held]}` })) ?? [],
);

function pickFrom(from: PickFrom): void {
  const group = from === "group" && first ? { group: first.number, position: 0 } : {};
  properties.setRandom({ from, ...group });
}
</script>

<Section title={t("terrain.prop.random")}>
  <div class="mb-1.5">
    <Rows wide>
      <SelectRow
        label={t("terrain.prop.randomFrom")}
        options={from}
        value={random.from}
        missing={t("terrain.prop.randomGroup")}
        onpick={pickFrom}
      />
      {#if random.from === "any"}
        {#if !isBuilding}
          <SelectRow
            label={t("terrain.prop.level")}
            options={levels}
            value={random.level}
            onpick={(level) => properties.setRandom({ level })}
          />
        {/if}
        {#if isItem}
          <SelectRow
            label={t("terrain.prop.itemClass")}
            options={classes}
            value={random.class}
            missing={t("terrain.itemClass.equipment")}
            onpick={(number) => properties.setRandom({ class: number })}
          />
        {/if}
      {:else if random.from === "group"}
        <SelectRow
          label={t("terrain.prop.group")}
          options={groups.map(({ number, name }) => ({ of: number, name }))}
          value={random.group}
          onpick={(group) => properties.setRandom({ group, position: 0 })}
        />
        <SelectRow
          label={t("terrain.prop.position")}
          options={positions}
          value={random.position}
          missing={`${random.position + 1}`}
          onpick={(position) => properties.setRandom({ position })}
        />
      {/if}
    </Rows>
  </div>
  {#if random.from === "list"}
    <Chances
      {lists}
      chances={random.list}
      kind={isItem ? "item" : "unit"}
      onset={(list) => properties.setRandom({ list })}
    />
  {/if}
</Section>
