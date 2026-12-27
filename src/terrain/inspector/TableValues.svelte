<script lang="ts">
/** The values of an item table or a random group chosen in the contents. */
import type { ItemTable, RandomGroup } from "../../bridge/index.ts";
import { Rows, Section, TextButton, TextRow, t } from "../../controls/index.ts";
import type { ObjectLists } from "../../lists/index.ts";
import DropSets from "../parts/DropSets.svelte";
import type { TerrainEditor } from "../terrain.svelte.ts";
import { firstValue } from "./firstValue.ts";
import GroupLines from "./GroupLines.svelte";

type Props = { editor: TerrainEditor; lists: ObjectLists } & (
  | { table: ItemTable; group?: undefined }
  | { group: RandomGroup; table?: undefined }
);

let { editor, lists, table, group }: Props = $props();

const { tables } = $derived(editor);
const title = $derived(table ? t("terrain.table") : t("terrain.group"));
</script>

<Section {title} class="flex flex-col gap-3">
  <div {@attach firstValue(editor)}>
    <Rows>
      <TextRow
        label={t("terrain.name")}
        value={(table ?? group)?.name ?? ""}
        onset={(name) => (table ? tables.setTable({ name }) : tables.setGroup({ name }))}
      />
    </Rows>
  </div>
  {#if tables.refused}<p class="m-0 text-warning" role="alert">{tables.refused}</p>{/if}
  {#if table}
    <DropSets
      {lists}
      sets={table.sets}
      onadd={tables.wait}
      onset={(sets) => tables.setTable({ sets })}
    />
  {:else if group}
    <GroupLines {lists} {group} onset={tables.setGroup} onremove={tables.removePosition} />
  {/if}
  <div><TextButton onclick={tables.remove}>{t("terrain.remove")}</TextButton></div>
</Section>
