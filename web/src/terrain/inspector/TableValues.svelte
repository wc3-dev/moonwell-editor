<script lang="ts">
/** The values of an item table or a random group chosen in the contents. */
import type { ItemTable, RandomGroup } from "../../bridge/index.ts";
import { TextButton, t } from "../../controls/index.ts";
import type { ObjectLists } from "../../lists/index.ts";
import { TextValue, ValueSection } from "../../values/index.ts";
import DropSets from "../parts/DropSets.svelte";
import type { TerrainEditor } from "../terrain.svelte.ts";
import { firstValue } from "./firstValue.ts";
import GroupLines from "./GroupLines.svelte";

type Props = { editor: TerrainEditor; lists: ObjectLists } & (
  | { table: ItemTable; group?: undefined }
  | { group: RandomGroup; table?: undefined }
);

let { editor, lists, table, group }: Props = $props();

const { folding, tables } = $derived(editor);
const title = $derived(table ? t("terrain.table") : t("terrain.group"));
</script>

<ValueSection {title} {folding}>
  <div {@attach firstValue(editor)}>
    <TextValue
      label={t("terrain.name")}
      value={(table ?? group)?.name ?? ""}
      onset={(name) => (table ? tables.setTable({ name }) : tables.setGroup({ name }))}
    />
  </div>
  {#if tables.refused}<p class="m-0 px-2 py-1 text-warning" role="alert">{tables.refused}</p>{/if}
  {#if table}
    <div class="px-2 pt-1.5">
      <DropSets
        {lists}
        sets={table.sets}
        onadd={tables.wait}
        onset={(sets) => tables.setTable({ sets })}
      />
    </div>
  {/if}
  <div class="px-2 py-1.5"><TextButton onclick={tables.remove}>{t("terrain.remove")}</TextButton></div>
</ValueSection>
{#if group}
  <GroupLines {lists} {group} {folding} onset={tables.setGroup} onremove={tables.removePosition} />
{/if}
