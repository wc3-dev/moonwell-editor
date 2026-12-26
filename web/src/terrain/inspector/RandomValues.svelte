<script lang="ts">
/** What a thing that is picked by chance turns into when the game starts. */
import {
  type PickFrom,
  type RandomGroup,
  type RandomPick,
  type ThingProperties,
  thingRules,
} from "../../bridge/index.ts";
import { Rows, Section, SelectRow, t } from "../../controls/index.ts";
import type { ObjectLists } from "../../lists/index.ts";
import { positionNames } from "../looks.ts";
import Chances from "../parts/Chances.svelte";
import { itemClasses, mostItemLevel } from "../types.ts";
import type { ChosenValues } from "./chosenValues.svelte.ts";
import Differ from "./Differ.svelte";
import Refused from "./Refused.svelte";

type Props = {
  values: ChosenValues;
  now: ThingProperties;
  random: RandomPick;
  lists: ObjectLists;
  /** The map's random groups. */
  groups: readonly RandomGroup[];
};

let { values, now, random, lists, groups }: Props = $props();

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
const classes = itemClasses.map(({ number, name }) => ({ of: number, name }));
const positions = $derived(
  groups
    .find(({ number }) => number === random.group)
    ?.positions.map((held, at) => ({ of: at, name: `${at + 1} · ${positionNames[held]}` })) ?? [],
);

function pickFrom(from: PickFrom): void {
  const group = from === "group" && first ? { group: first.number, position: 0 } : {};
  values.setRandom({ from, ...group });
}
</script>

<Section title={t("terrain.prop.random")}>
  <Differ {values} of="random" />
  <div class="mb-1.5">
    <Rows>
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
            onpick={(level) => values.setRandom({ level })}
          />
        {/if}
        {#if isItem}
          <SelectRow
            label={t("terrain.prop.itemClass")}
            options={classes}
            value={random.class}
            missing={t("terrain.itemClass.equipment")}
            onpick={(number) => values.setRandom({ class: number })}
          />
        {/if}
      {:else if random.from === "group"}
        <SelectRow
          label={t("terrain.prop.group")}
          options={groups.map(({ number, name }) => ({ of: number, name }))}
          value={random.group}
          onpick={(group) => values.setRandom({ group, position: 0 })}
        />
        <SelectRow
          label={t("terrain.prop.position")}
          options={positions}
          value={random.position}
          missing={`${random.position + 1}`}
          onpick={(position) => values.setRandom({ position })}
        />
      {/if}
      <Refused {values} of={["random"]} />
    </Rows>
  </div>
  {#if random.from === "list"}
    <Chances
      {lists}
      chances={random.list}
      kind={isItem ? "item" : "unit"}
      onadd={(list) => values.wait({ random: { ...random, list } })}
      onset={(list) => values.setRandom({ list })}
    />
  {/if}
</Section>
