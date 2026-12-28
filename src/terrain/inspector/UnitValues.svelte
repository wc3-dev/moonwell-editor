<script lang="ts">
/** What units have besides their type: a hero's level and attributes, items, and abilities. */
import Plus from "@lucide/svelte/icons/plus";
import X from "@lucide/svelte/icons/x";
import { type ThingProperties, thingRules } from "../../bridge/index.ts";
import { IconButton, type Shell, TextButton, t } from "../../controls/index.ts";
import type { ObjectLists } from "../../lists/index.ts";
import {
  type Folding,
  NumberValue,
  ObjectValue,
  SwitchValue,
  ValueSection,
} from "../../values/index.ts";
import type { ChosenValues } from "./chosenValues.svelte.ts";
import Differ from "./Differ.svelte";
import Refused from "./Refused.svelte";
import ThingNumber from "./ThingNumber.svelte";

type Props = {
  values: ChosenValues;
  now: ThingProperties;
  lists: ObjectLists;
  folding: Folding;
  /** Goes to an item or an ability in the Object Editor. */
  onopen: Shell["showObject"];
};

let { values, now, lists, folding, onopen }: Props = $props();

const slots = Array.from({ length: thingRules.itemSlots }, (_, slot) => slot);
const attributes = [
  { of: "strength", name: t("terrain.prop.strength") },
  { of: "agility", name: t("terrain.prop.agility") },
  { of: "intelligence", name: t("terrain.prop.intelligence") },
] as const;
</script>

{#if values.has("level")}
  <ValueSection title={t("terrain.prop.hero")} {folding}>
    <ThingNumber {values} of="level" label={t("terrain.prop.level")} least={1} whole />
    {#each attributes as { of, name } (of)}
      <ThingNumber
        {values}
        {of}
        label={name}
        least={0}
        whole
        empty={0}
        placeholder={t("terrain.prop.itsTypes")}
      />
    {/each}
  </ValueSection>
{/if}
<ValueSection title={t("terrain.prop.items")} {folding}>
  <Differ {values} of="items" />
  {#each slots as slot (slot)}
    <ObjectValue
      {lists}
      label={t("terrain.prop.slot", { number: slot + 1 })}
      kind="item"
      value={now.items.find((held) => held.slot === slot)?.id ?? ""}
      {onopen}
      onpick={(id) => values.setItem(slot, id)}
    />
  {/each}
  <Refused {values} of={["items"]} />
</ValueSection>
<ValueSection title={t("terrain.prop.abilities")} {folding}>
  <Differ {values} of="abilities" />
  {#each now.abilities as { id, level, autocast }, at (at)}
    {@const takeOut = () => values.setAbilities(now.abilities.toSpliced(at, 1))}
    <ObjectValue
      {lists}
      label={t("terrain.prop.ability", { number: at + 1 })}
      kind="ability"
      value={id}
      asks={id === ""}
      {onopen}
      onpick={(id) => (id ? values.setAbility(at, { id }) : takeOut())}
    >
      {#if id === ""}
        <IconButton name={t("terrain.takeOut")} icon={X} size={13} onclick={takeOut} />
      {/if}
    </ObjectValue>
    <NumberValue
      label={t("terrain.prop.level")}
      inset
      value={level}
      least={1}
      whole
      onset={(level) => values.setAbility(at, { level })}
    />
    <SwitchValue
      label={t("terrain.prop.autocast")}
      inset
      on={autocast}
      onset={(autocast) => values.setAbility(at, { autocast })}
    />
  {/each}
  <Refused {values} of={["abilities"]} />
  <div class="px-2 py-1.5">
    <TextButton
      disabled={now.abilities.some(({ id }) => id === "")}
      onclick={() =>
        values.setAbilities([...now.abilities, { id: "", autocast: false, level: 1 }])}
    >
      <Plus size={12} />{t("terrain.prop.addAbility")}
    </TextButton>
  </div>
</ValueSection>
