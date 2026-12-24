<script lang="ts">
/** One of the map's tiles or cliff types made another, on the whole map or in the piece of terrain chosen; or the two swapped. */
import { part } from "../../bridge/index.ts";
import { Choice, t, tCount } from "../../controls/index.ts";
import CheckRow from "../parts/CheckRow.svelte";
import Rows from "../parts/Rows.svelte";
import SelectRow from "../parts/SelectRow.svelte";
import type { TerrainEditor } from "../terrain.svelte.ts";
import { Asking } from "./asking.svelte.ts";
import EditDialog from "./EditDialog.svelte";
import { type TypeList, typesOf } from "./tilesetPlan.ts";

let { editor, onclose }: { editor: TerrainEditor; onclose: () => void } = $props();

const messages = part("terrain");

const { chosen, drawn, mode, offers } = $derived(editor);
// svelte-ignore state_referenced_locally
const asking = new Asking(drawn);

const lists: { of: TypeList; name: string }[] = [
  { of: "tiles", name: t("terrain.tiles") },
  { of: "cliffs", name: t("terrain.tileset.cliffs") },
];
let list = $state<TypeList>("tiles");
let swap = $state(false);
let inArea = $state(true);

const view = $derived(offers.tileset.get({ mode }));
const types = $derived.by(() => {
  if (!view) return [];
  const all = typesOf(view, list);
  return view[list].map(({ id, corners }) => ({
    of: id,
    name: `${all.get(id)?.name ?? id} · ${tCount("terrain.corners", corners)}`,
  }));
});

// What was picked, as long as the map has it.
let picked = $state.raw({ from: "", to: "" });
const listed = (id: string) => types.find(({ of }) => of === id)?.of;
const from = $derived(listed(picked.from) ?? types[0]?.of ?? "");
const to = $derived(listed(picked.to) ?? types.find(({ of }) => of !== from)?.of ?? "");

const replace = () =>
  asking.send(
    () =>
      messages.replaceTiles({
        from,
        to,
        cliffs: list === "cliffs",
        swap,
        area: inArea ? chosen.area : null,
      }),
    (corners) => tCount("terrain.changedCorners", corners),
  );
</script>

<EditDialog
  title={t("terrain.replace.tiles")}
  {asking}
  problem={offers.tileset.problem({ mode })}
  action={{ name: t("terrain.replace.do"), ready: to !== "" && from !== to, run: replace }}
  stays
  {onclose}
>
  <div class="flex flex-col gap-2">
    <Choice label={t("terrain.type")} options={lists} bind:value={list} />
    <Rows>
      <SelectRow
        label={t("terrain.replace.from")}
        options={types}
        value={from}
        onpick={(from) => (picked = { from, to })}
      />
      <SelectRow
        label={t("terrain.replace.to")}
        options={types}
        value={to}
        onpick={(to) => (picked = { from, to })}
      />
    </Rows>
    <div class="flex flex-col gap-1">
      <CheckRow name={t("terrain.replace.swap")} on={swap} onchange={(on) => (swap = on)} />
      {#if chosen.area}
        <CheckRow name={t("terrain.inArea")} on={inArea} onchange={(on) => (inArea = on)} />
      {/if}
    </div>
  </div>
</EditDialog>
