<script lang="ts">
/** What a unit has besides its type: a hero's level and attributes, items, abilities, and where its waygate leads. */
import Plus from "@lucide/svelte/icons/plus";
import X from "@lucide/svelte/icons/x";
import { type RegionMark, type ThingProperties, thingRules } from "../../bridge/index.ts";
import { IconButton, t } from "../../controls/index.ts";
import type { ObjectLists } from "../../lists/index.ts";
import CheckRow from "../parts/CheckRow.svelte";
import NumberInput from "../parts/NumberInput.svelte";
import NumberRow from "../parts/NumberRow.svelte";
import Rows from "../parts/Rows.svelte";
import Section from "../parts/Section.svelte";
import SelectRow from "../parts/SelectRow.svelte";
import TextButton from "../parts/TextButton.svelte";
import TypePick from "../parts/TypePick.svelte";
import type { Properties } from "./properties.svelte.ts";

type Props = {
  properties: Properties;
  now: ThingProperties;
  lists: ObjectLists;
  regions: readonly RegionMark[];
};

let { properties, now, lists, regions }: Props = $props();

const { set } = $derived(properties);
const slots = Array.from({ length: thingRules.itemSlots }, (_, slot) => slot);
const attributes = [
  { value: "strength", name: t("terrain.prop.strength") },
  { value: "agility", name: t("terrain.prop.agility") },
  { value: "intelligence", name: t("terrain.prop.intelligence") },
] as const;
const waygates = $derived([
  { of: -1, name: t("terrain.prop.waygateNone") },
  ...regions.map(({ creation, name }) => ({ of: creation, name })),
]);
</script>

{#if properties.isHero}
  <Section title={t("terrain.prop.hero")}>
    <div class="grid grid-cols-2 gap-x-5 gap-y-1">
      <Rows wide>
        <NumberRow
          label={t("terrain.prop.level")}
          value={now.level}
          least={1}
          whole
          onset={(level) => set({ level })}
        />
      </Rows>
      {#each attributes as { value, name } (value)}
        <Rows wide>
          <NumberRow
            label={name}
            value={now[value]}
            least={0}
            whole
            empty={0}
            placeholder={t("terrain.prop.itsTypes")}
            onset={(points) => set({ [value]: points })}
          />
        </Rows>
      {/each}
    </div>
  </Section>
{/if}
<Section title={t("terrain.prop.items")}>
  <div class="grid grid-cols-2 gap-x-5 gap-y-1">
    {#each slots as slot (slot)}
      <TypePick
        {lists}
        label={t("terrain.prop.slot", { number: slot + 1 })}
        kind="item"
        value={now.items.find((held) => held.slot === slot)?.id ?? ""}
        none={t("terrain.prop.slotEmpty", { number: slot + 1 })}
        clears
        onpick={(id) => properties.setItem(slot, id)}
      />
    {/each}
  </div>
</Section>
<Section title={t("terrain.prop.abilities")}>
  <div class="flex flex-col items-start gap-1">
    {#each now.abilities as { id, level, autocast }, at (at)}
      <div class="grid w-full grid-cols-[minmax(0,1fr)_60px_auto_20px] items-center gap-2">
        <TypePick
          {lists}
          label={t("terrain.type")}
          kind="ability"
          value={id}
          asks={id === ""}
          onpick={(id) => properties.setAbility(at, { id })}
        />
        <NumberInput
          label={t("terrain.prop.level")}
          value={level}
          least={1}
          whole
          onset={(level) => properties.setAbility(at, { level })}
        />
        <CheckRow
          name={t("terrain.prop.autocast")}
          on={autocast}
          onchange={(autocast) => properties.setAbility(at, { autocast })}
        />
        <IconButton
          name={t("terrain.takeOut")}
          icon={X}
          size={13}
          onclick={() => set({ abilities: now.abilities.toSpliced(at, 1) })}
        />
      </div>
    {/each}
    <TextButton
      disabled={now.abilities.some(({ id }) => id === "")}
      onclick={() => set({ abilities: [...now.abilities, { id: "", autocast: false, level: 1 }] })}
    >
      <Plus size={12} />{t("terrain.prop.addAbility")}
    </TextButton>
  </div>
</Section>
<Rows wide>
  <SelectRow
    label={t("terrain.prop.waygate")}
    options={waygates}
    value={now.waygate}
    onpick={(waygate) => set({ waygate })}
  />
</Rows>
