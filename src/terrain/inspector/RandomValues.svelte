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
import { positionsFor, tableName } from "../parts/chances.ts";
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
/** The groups that have a position for it. */
const usable = $derived(groups.filter((group) => positionsFor(group, isItem).length > 0));
const [first] = $derived(usable);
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
const group = $derived(groups.find(({ number }) => number === random.group));
const positions = $derived(
  (group ? positionsFor(group, isItem) : []).map(({ at, held }) => ({
    of: at,
    name: `${at + 1} · ${positionNames[held]}`,
  })),
);
/** While they differ, no list shows what the first has: that can be picked for all of them too. */
const isOpen = $derived(values.isOpen("random"));
const several = $derived(isOpen ? t("terrain.prop.several") : undefined);

/** Has it picked from the first position of a group that is for it. */
function pickGroup(number: number): void {
  const picked = usable.find((group) => group.number === number);
  const [place] = picked ? positionsFor(picked, isItem) : [];
  if (place) values.setRandom({ from: "group", group: number, position: place.at });
}

function pickFrom(from: PickFrom): void {
  if (from === "group" && random.from !== "group" && first) pickGroup(first.number);
  else values.setRandom({ from });
}
</script>

<Section title={t("terrain.prop.random")}>
  <Differ {values} of="random" />
  <div class="mb-1.5">
    <Rows>
      <SelectRow
        label={t("terrain.prop.randomFrom")}
        options={from}
        value={isOpen ? null : random.from}
        missing={several ?? t("terrain.prop.randomGroup")}
        onpick={pickFrom}
      />
      {#if random.from === "any"}
        {#if !isBuilding}
          <SelectRow
            label={t("terrain.prop.level")}
            options={levels}
            value={isOpen ? null : random.level}
            missing={several}
            onpick={(level) => values.setRandom({ level })}
          />
        {/if}
        {#if isItem}
          <SelectRow
            label={t("terrain.prop.itemClass")}
            options={classes}
            value={isOpen ? null : random.class}
            missing={several ?? t("terrain.itemClass.equipment")}
            onpick={(number) => values.setRandom({ class: number })}
          />
        {/if}
      {:else if random.from === "group"}
        <SelectRow
          label={t("terrain.prop.group")}
          options={usable.map((group) => ({ of: group.number, name: tableName(group) }))}
          value={isOpen ? null : random.group}
          missing={several ?? (group && tableName(group))}
          onpick={pickGroup}
        />
        <SelectRow
          label={t("terrain.prop.position")}
          options={positions}
          value={isOpen ? null : random.position}
          missing={several ?? `${random.position + 1}`}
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
