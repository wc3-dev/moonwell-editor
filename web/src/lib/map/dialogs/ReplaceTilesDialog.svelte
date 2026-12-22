<script lang="ts">
/** One tile or cliff type made another over the whole map, or in the piece of terrain chosen; or the two swapped. */
import { terrainTileset, terrainWhole } from "../../api.ts";
import type { TilesetView } from "../../bridge.gen.ts";
import { errorText } from "../../errors.ts";
import { t, tCount } from "../../text.ts";
import Dialog from "../../ui/Dialog.svelte";
import DialogButton from "../../ui/DialogButton.svelte";
import { boxClass } from "../dock.ts";
import { mapActions, terrainTools } from "../terrainTools.svelte.ts";

type Props = { mode: string; onclose: () => void };

let { mode, onclose }: Props = $props();

let view = $state.raw<TilesetView | null>(null);
let cliffs = $state(false);
let from = $state("");
let to = $state("");
let swap = $state(false);
let inArea = $state(terrainTools.area !== null);
let said = $state("");
let refused = $state("");
let busy = $state(false);

async function read(): Promise<void> {
  try {
    view = await terrainTileset(mode);
  } catch (error) {
    refused = errorText(error);
  }
}
$effect(() => void read());

const types = $derived.by(() => {
  const names = new Map(
    (cliffs ? view?.allCliffs : view?.allTiles)?.map((each) => [each.id, each.name]),
  );
  return ((cliffs ? view?.cliffs : view?.tiles) ?? []).map((each) => ({
    id: each.id,
    name: names.get(each.id) ?? each.id,
    corners: each.corners,
  }));
});
$effect(() => {
  if (!types.some((each) => each.id === from)) from = types[0]?.id ?? "";
  if (!types.some((each) => each.id === to)) to = types[1]?.id ?? types[0]?.id ?? "";
});

async function apply(): Promise<void> {
  busy = true;
  said = "";
  refused = "";
  const area = inArea ? $state.snapshot(terrainTools.area) : null;
  const result = await mapActions.now?.whole(() =>
    terrainWhole.replaceTiles({ mode, from, to, cliffs, swap, area }),
  );
  busy = false;
  if (typeof result === "string") refused = result;
  else if (result) said = tCount("terrain.changedCorners", result.changed);
  void read();
}
</script>

{#snippet choice(label: string, value: string, set: (id: string) => void)}
  <label class="contents">
    <span>{label}</span>
    <select class={boxClass} {value} onchange={(event) => set(event.currentTarget.value)}>
      {#each types as type (type.id)}
        <option value={type.id}>{type.name} · {tCount("terrain.cornerCount", type.corners)}</option>
      {/each}
    </select>
  </label>
{/snippet}

<Dialog title={t("terrain.menu.replaceTiles")} oncancel={onclose} focus={false}>
  <div class="mb-2 flex gap-4">
    <label class="flex items-center gap-1.5"
      ><input type="radio" name="replace-what" checked={!cliffs} onchange={() => (cliffs = false)} />{t("terrain.tiles")}</label
    >
    <label class="flex items-center gap-1.5"
      ><input type="radio" name="replace-what" checked={cliffs} onchange={() => (cliffs = true)} />{t("terrain.cliffTypes")}</label
    >
  </div>
  <div class="grid grid-cols-[72px_minmax(0,1fr)] items-center gap-x-2 gap-y-1">
    {@render choice(t("terrain.replace.from"), from, (id) => (from = id))}
    {@render choice(t("terrain.replace.to"), to, (id) => (to = id))}
  </div>
  <label class="mt-2 flex items-center gap-2"><input type="checkbox" bind:checked={swap} />{t("terrain.replace.swap")}</label>
  {#if terrainTools.area}
    <label class="flex items-center gap-2"><input type="checkbox" bind:checked={inArea} />{t("terrain.inArea")}</label>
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
