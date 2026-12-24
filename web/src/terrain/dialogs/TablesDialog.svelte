<script lang="ts">
/**
 * The map's item tables, which placed things can drop from, or its random groups, whose lines the game picks from when it
 * starts.
 */
import { type MapTables, part } from "../../bridge/index.ts";
import { t } from "../../controls/index.ts";
import type { ObjectLists } from "../../lists/index.ts";
import type { TerrainEditor } from "../terrain.svelte.ts";
import { Asking } from "./asking.svelte.ts";
import { newGroup } from "./chances.ts";
import Drops from "./Drops.svelte";
import EditDialog from "./EditDialog.svelte";
import GroupLines from "./GroupLines.svelte";
import Named from "./Named.svelte";

type Props = {
  editor: TerrainEditor;
  lists: ObjectLists;
  what: "items" | "groups";
  onclose: () => void;
};

let { editor, lists, what, onclose }: Props = $props();

const messages = part("terrain");

const { drawn, offers } = $derived(editor);
// svelte-ignore state_referenced_locally
const asking = new Asking(drawn);

/** What was changed; null while nothing is. */
let edit = $state.raw<MapTables | null>(null);
const tables = $derived(edit ?? offers.tables.get({}));
const title = $derived(what === "items" ? t("terrain.tables.items") : t("terrain.tables.groups"));

const newTable = (number: number) => ({
  number,
  name: t("terrain.tables.newTable", { number: number + 1 }),
  sets: [],
});

async function apply(): Promise<void> {
  const tables = edit;
  if (!tables || (await asking.send(() => messages.setTables(tables)))) onclose();
}
</script>

<EditDialog
  {title}
  {asking}
  problem={offers.tables.problem({})}
  action={{ name: t("terrain.apply"), ready: tables !== null, run: apply }}
  large
  {onclose}
>
  {#if tables && what === "items"}
    <Named
      label={title}
      items={tables.items}
      make={newTable}
      onset={(items) => (edit = { ...tables, items })}
      none={t("terrain.tables.noTables")}
    >
      {#snippet children(table, set)}
        <Drops {lists} sets={table.sets} onset={(sets) => set({ sets })} />
      {/snippet}
    </Named>
  {:else if tables}
    <Named
      label={title}
      items={tables.groups}
      make={(number) => newGroup(number, t("terrain.tables.newGroup", { number: number + 1 }))}
      onset={(groups) => (edit = { ...tables, groups })}
      none={t("terrain.tables.noGroups")}
    >
      {#snippet children(group, set)}
        <GroupLines {lists} {group} onset={set} />
      {/snippet}
    </Named>
  {/if}
</EditDialog>
