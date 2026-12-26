<script lang="ts">
/** What units have besides their type: a hero's level and attributes, items, and abilities. */
import Plus from "@lucide/svelte/icons/plus";
import X from "@lucide/svelte/icons/x";
import { type ThingProperties, thingRules } from "../../bridge/index.ts";
import {
  CheckRow,
  IconButton,
  NumberInput,
  Row,
  Rows,
  Section,
  TextButton,
  t,
} from "../../controls/index.ts";
import type { ObjectLists } from "../../lists/index.ts";
import TypePick from "../parts/TypePick.svelte";
import type { ChosenValues } from "./chosenValues.svelte.ts";
import Differ from "./Differ.svelte";
import Refused from "./Refused.svelte";
import ValueRow from "./ValueRow.svelte";

type Props = { values: ChosenValues; now: ThingProperties; lists: ObjectLists };

let { values, now, lists }: Props = $props();

const slots = Array.from({ length: thingRules.itemSlots }, (_, slot) => slot);
const attributes = [
  { of: "strength", name: t("terrain.prop.strength") },
  { of: "agility", name: t("terrain.prop.agility") },
  { of: "intelligence", name: t("terrain.prop.intelligence") },
] as const;
</script>

{#if values.has("level")}
  <Section title={t("terrain.prop.hero")}>
    <Rows>
      <ValueRow {values} of="level" label={t("terrain.prop.level")} least={1} whole />
      {#each attributes as { of, name } (of)}
        <ValueRow
          {values}
          {of}
          label={name}
          least={0}
          whole
          empty={0}
          placeholder={t("terrain.prop.itsTypes")}
        />
      {/each}
    </Rows>
  </Section>
{/if}
<Section title={t("terrain.prop.items")}>
  <Differ {values} of="items" />
  <Rows>
    {#each slots as slot (slot)}
      {@const label = t("terrain.prop.slot", { number: slot + 1 })}
      <Row {label}>
        <TypePick
          {lists}
          {label}
          kind="item"
          value={now.items.find((held) => held.slot === slot)?.id ?? ""}
          none={t("terrain.prop.slotEmpty")}
          clears
          onpick={(id) => values.setItem(slot, id)}
        />
      </Row>
    {/each}
    <Refused {values} of={["items"]} />
  </Rows>
</Section>
<Section title={t("terrain.prop.abilities")}>
  <Differ {values} of="abilities" />
  <div class="flex flex-col items-start gap-1.5">
    {#each now.abilities as { id, level, autocast }, at (at)}
      <div class="grid w-full grid-cols-[minmax(0,1fr)_20px] items-center gap-1">
        <TypePick
          {lists}
          label={t("terrain.type")}
          kind="ability"
          value={id}
          asks={id === ""}
          onpick={(id) => values.setAbility(at, { id })}
        />
        <IconButton
          name={t("terrain.takeOut")}
          icon={X}
          size={13}
          onclick={() => values.setAbilities(now.abilities.toSpliced(at, 1))}
        />
        <div class="flex items-center gap-2 text-soft">
          {t("terrain.prop.level")}
          <div class="w-14">
            <NumberInput
              label={t("terrain.prop.level")}
              value={level}
              least={1}
              whole
              onset={(level) => values.setAbility(at, { level })}
            />
          </div>
          <CheckRow
            name={t("terrain.prop.autocast")}
            on={autocast}
            onchange={(autocast) => values.setAbility(at, { autocast })}
          />
        </div>
      </div>
    {/each}
    <Refused {values} of={["abilities"]} />
    <TextButton
      disabled={now.abilities.some(({ id }) => id === "")}
      onclick={() =>
        values.setAbilities([...now.abilities, { id: "", autocast: false, level: 1 }])}
    >
      <Plus size={12} />{t("terrain.prop.addAbility")}
    </TextButton>
  </div>
</Section>
