<script lang="ts">
/** The placed things of one type made another, on the whole map or among those chosen; or the two types swapped. */
import { terrainReplaceThings } from "../../api.ts";
import type { PlaceKind } from "../../bridge.gen.ts";
import { type TextKey, t, tCount } from "../../text.ts";
import Dialog from "../../ui/Dialog.svelte";
import DialogButton from "../../ui/DialogButton.svelte";
import { boxClass } from "../dock.ts";
import TypePick from "../TypePick.svelte";
import { chosen, mapActions } from "../terrainTools.svelte.ts";
import { objectKind, randomThings } from "../types.ts";

type Props = { onclose: () => void };

let { onclose }: Props = $props();

const placeKinds: { kind: PlaceKind; key: TextKey }[] = [
  { kind: "Unit", key: "mapView.layer.units" },
  { kind: "Item", key: "mapView.layer.items" },
  { kind: "Destructable", key: "mapView.layer.destructables" },
  { kind: "Doodad", key: "mapView.layer.doodads" },
];
const first = chosen.things.find((thing) => thing.kind !== "StartLocation");
let kind = $state<PlaceKind>(first?.kind ?? "Doodad");
let from = $state(first?.typeId ?? "");
let to = $state("");
let swap = $state(false);
let vary = $state(false);
let among = $state(chosen.things.length > 1);
let said = $state("");
let refused = $state("");
let busy = $state(false);

const kinds = $derived([objectKind[kind] ?? "unit"]);
/** How many of the type there are, among those looked at. */
const count = $derived.by(() => {
  void said;
  const things = among ? chosen.things : (mapActions.now?.scene()?.things ?? []);
  return things.filter((thing) => thing.kind === kind && thing.typeId === from).length;
});

async function apply(): Promise<void> {
  busy = true;
  said = "";
  refused = "";
  const numbers = among ? chosen.things.map((thing) => thing.number) : null;
  const result = await mapActions.now?.whole(() =>
    terrainReplaceThings({ kind, from, to, swap, vary, numbers }),
  );
  busy = false;
  if (typeof result === "string") refused = result;
  else if (result) said = tCount("terrain.changedThings", result.changed);
}
</script>

<Dialog title={t("terrain.menu.replaceThings")} oncancel={onclose} focus={false}>
  <div class="grid grid-cols-[72px_minmax(0,1fr)] items-center gap-x-2 gap-y-1">
    <label class="contents">
      <span>{t("terrain.placeKind")}</span>
      <select
        class={boxClass}
        value={kind}
        onchange={(event) => {
          kind = event.currentTarget.value as PlaceKind;
          from = "";
          to = "";
        }}
      >
        {#each placeKinds as each (each.kind)}<option value={each.kind}>{t(each.key)}</option>{/each}
      </select>
    </label>
    <span>{t("terrain.replace.from")}</span>
    <TypePick {kinds} others={randomThings[kind]} value={from} label={t("terrain.replace.from")} onpick={(id) => (from = id)} />
    <span>{t("terrain.replace.to")}</span>
    <TypePick {kinds} others={randomThings[kind]} value={to} label={t("terrain.replace.to")} onpick={(id) => (to = id)} />
  </div>
  {#if from}<p class="mb-0 mt-1.5 text-faint">{tCount("terrain.replace.count", count)}</p>{/if}
  <label class="mt-2 flex items-center gap-2"><input type="checkbox" bind:checked={swap} />{t("terrain.replace.swap")}</label>
  {#if kind === "Doodad" || kind === "Destructable"}
    <label class="flex items-center gap-2"><input type="checkbox" bind:checked={vary} />{t("terrain.replace.vary")}</label>
  {/if}
  {#if chosen.things.length > 0}
    <label class="flex items-center gap-2"><input type="checkbox" bind:checked={among} />{t("terrain.replace.among")}</label>
  {/if}
  {#if said}<p class="mb-0 mt-2 text-normal" role="status">{said}</p>{/if}
  {#if refused}<p class="mb-0 mt-2 text-warning">{refused}</p>{/if}
  {#snippet actions()}
    <DialogButton onclick={onclose}>{t("dialog.close")}</DialogButton>
    <DialogButton look="primary" disabled={busy || !from || !to || from === to} onclick={apply}
      >{t("terrain.replace.do")}</DialogButton
    >
  {/snippet}
</Dialog>
