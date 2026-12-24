<script lang="ts">
/** The placed things of one type made another, on the whole map or among those chosen; or the two types swapped. */
import { part, type ThingKind } from "../../bridge/index.ts";
import { t, tCount } from "../../controls/index.ts";
import type { ObjectLists } from "../../lists/index.ts";
import { objectKindOf, thingLooks } from "../looks.ts";
import CheckRow from "../parts/CheckRow.svelte";
import Row from "../parts/Row.svelte";
import Rows from "../parts/Rows.svelte";
import SelectRow from "../parts/SelectRow.svelte";
import TypePick from "../parts/TypePick.svelte";
import type { TerrainEditor } from "../terrain.svelte.ts";
import { randomOf } from "../types.ts";
import { Asking } from "./asking.svelte.ts";
import EditDialog from "./EditDialog.svelte";

type Props = { editor: TerrainEditor; lists: ObjectLists; onclose: () => void };

let { editor, lists, onclose }: Props = $props();

const messages = part("terrain");
const kinds = (["unit", "item", "destructable", "doodad"] as const).map((of) => ({
  of: of as ThingKind,
  name: thingLooks[of].name,
}));

const { chosen, drawn } = $derived(editor);
// svelte-ignore state_referenced_locally
const asking = new Asking(drawn);

// svelte-ignore state_referenced_locally
const first = chosen.things.find(({ kind }) => kind !== "startLocation");
let kind = $state<ThingKind>(first?.kind ?? "doodad");
let from = $state(first?.typeId ?? "");
let to = $state("");
let swap = $state(false);
let vary = $state(false);
// svelte-ignore state_referenced_locally
let among = $state(chosen.things.length > 1);

const objects = $derived(objectKindOf(kind) ?? "unit");
/** How many of the type there are among those looked at. */
const count = $derived(
  [...(among ? chosen.things : drawn.things.values())].filter(
    (thing) => thing.kind === kind && thing.typeId === from,
  ).length,
);

const replace = () =>
  asking.send(
    () =>
      messages.replaceThings({
        kind,
        from,
        to,
        swap,
        vary,
        numbers: among ? chosen.numbers : null,
      }),
    (things) => tCount("terrain.changedThings", things),
  );

function use(other: ThingKind): void {
  kind = other;
  from = "";
  to = "";
}
</script>

<EditDialog
  title={t("terrain.replace.things")}
  {asking}
  problem={lists.problem(objects)}
  action={{
    name: t("terrain.replace.do"),
    ready: from !== "" && to !== "" && from !== to,
    run: replace,
  }}
  stays
  {onclose}
>
  <Rows>
    <SelectRow label={t("terrain.placeKind")} options={kinds} value={kind} onpick={use} />
    <Row label={t("terrain.replace.from")}>
      <TypePick
        {lists}
        label={t("terrain.replace.from")}
        kind={objects}
        value={from}
        others={randomOf(kind)}
        onpick={(id) => (from = id)}
      />
    </Row>
    <Row label={t("terrain.replace.to")}>
      <TypePick
        {lists}
        label={t("terrain.replace.to")}
        kind={objects}
        value={to}
        others={randomOf(kind)}
        onpick={(id) => (to = id)}
      />
    </Row>
  </Rows>
  {#if from}<p class="mt-1.5 mb-0 text-faint">{tCount("terrain.replace.count", count)}</p>{/if}
  <div class="mt-2 flex flex-col gap-1">
    <CheckRow name={t("terrain.replace.swap")} on={swap} onchange={(on) => (swap = on)} />
    {#if kind === "doodad" || kind === "destructable"}
      <CheckRow name={t("terrain.replace.vary")} on={vary} onchange={(on) => (vary = on)} />
    {/if}
    {#if chosen.things.length > 0}
      <CheckRow name={t("terrain.replace.among")} on={among} onchange={(on) => (among = on)} />
    {/if}
  </div>
</EditDialog>
