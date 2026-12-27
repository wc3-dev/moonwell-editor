<script lang="ts">
/** What units and destructables drop when they die: nothing, from a table of the map's, or from sets of their own. */
import { Rows, Section, SelectRow, t } from "../../controls/index.ts";
import type { ObjectLists } from "../../lists/index.ts";
import type { Offers } from "../offers.svelte.ts";
import { tableName } from "../parts/chances.ts";
import DropSets from "../parts/DropSets.svelte";
import type { ChosenValues, Dropping } from "./chosenValues.svelte.ts";
import Differ from "./Differ.svelte";
import Refused from "./Refused.svelte";

type Props = { values: ChosenValues; offers: Offers; lists: ObjectLists };

let { values, offers, lists }: Props = $props();

const { now } = $derived(values);
const options = $derived<{ of: Dropping; name: string }[]>([
  { of: "none", name: t("terrain.nothing") },
  ...(offers.tables.get({})?.items.map((table) => ({ of: table.number, name: tableName(table) })) ??
    []),
  { of: "own", name: t("terrain.prop.ownDrops") },
]);
</script>

<Section title={t("terrain.prop.drops")}>
  <Differ {values} of="drops" />
  <Rows>
    <SelectRow
      label={t("terrain.type")}
      {options}
      value={values.isOpen("drops") ? null : values.dropping}
      missing={values.isOpen("drops") ? t("terrain.prop.several") : undefined}
      onpick={(what) => values.drop(what)}
    />
    <Refused {values} of={["drops"]} />
  </Rows>
  {#if values.dropping === "own" && now}
    <div class="mt-1.5">
      <DropSets
        {lists}
        sets={now.drops}
        onadd={(drops) => values.wait({ drops, dropTable: -1 })}
        onset={(drops) => values.set({ drops, dropTable: -1 })}
      />
    </div>
  {/if}
</Section>
