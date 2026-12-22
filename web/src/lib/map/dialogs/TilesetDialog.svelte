<script lang="ts">
/**
 * The map's tileset: its tiles and cliff types in the order the file lists them, added, taken off (with what the ground
 * that has them gets instead) and moved; or the whole of it turned into another tileset's.
 */
import ArrowDown from "@lucide/svelte/icons/arrow-down";
import ArrowUp from "@lucide/svelte/icons/arrow-up";
import X from "@lucide/svelte/icons/x";
import { iconUrl, terrainTileset, terrainTilesetConvert, terrainWhole } from "../../api.ts";
import type { TilesetEdit, TilesetView } from "../../bridge.gen.ts";
import { errorText } from "../../errors.ts";
import { t } from "../../text.ts";
import Dialog from "../../ui/Dialog.svelte";
import DialogButton from "../../ui/DialogButton.svelte";
import { boxClass, buttonClass, headingClass } from "../dock.ts";
import { mapActions } from "../terrainTools.svelte.ts";
import { editOf, listed, shifted, unlisted } from "../wholeMap.ts";

type Props = { mode: string; onclose: () => void };

let { mode, onclose }: Props = $props();

let view = $state.raw<TilesetView | null>(null);
let edit = $state.raw<TilesetEdit | null>(null);
let refused = $state("");
let busy = $state(false);

$effect(() => {
  terrainTileset(mode).then(
    (read) => {
      view = read;
      edit = editOf(read);
    },
    (error) => (refused = errorText(error)),
  );
});

/** The tilesets as groups of the types not listed: a type is under the first tileset that has it. */
const adding = $derived.by(() => {
  if (!view || !edit) return { tiles: [], cliffs: [] };
  const { tilesets, allTiles, allCliffs } = view;
  const current = edit;
  const group = (cliffs: boolean) => {
    const names = new Map((cliffs ? allCliffs : allTiles).map((each) => [each.id, each.name]));
    const used = new Set(cliffs ? current.cliffs : current.tiles);
    const groups = tilesets.map((each) => ({
      name: each.name,
      types: (cliffs ? each.cliffs : each.tiles).flatMap((id) => {
        if (used.has(id) || !names.has(id)) return [];
        used.add(id);
        return [{ id, name: names.get(id) ?? id }];
      }),
    }));
    const rest = [...names].flatMap(([id, name]) => (used.has(id) ? [] : [{ id, name }]));
    return [...groups, { name: t("terrain.tileset.others"), types: rest }].filter(
      (each) => each.types.length > 0,
    );
  };
  return { tiles: group(false), cliffs: group(true) };
});

const typeOf = (id: string, cliffs: boolean) =>
  (cliffs ? view?.allCliffs : view?.allTiles)?.find((each) => each.id === id);
const cornersOf = (id: string, cliffs: boolean) =>
  (cliffs ? view?.cliffs : view?.tiles)?.find((each) => each.id === id)?.corners ?? 0;

async function convert(letter: string): Promise<void> {
  try {
    edit = await terrainTilesetConvert(letter);
    refused = "";
  } catch (error) {
    refused = errorText(error);
  }
}

async function apply(): Promise<void> {
  const next = edit;
  if (!next) return;
  busy = true;
  const result = await mapActions.now?.whole(() => terrainWhole.tileset(next, mode));
  busy = false;
  if (typeof result === "string") refused = result;
  else onclose();
}
</script>

{#snippet list(cliffs: boolean, ids: string[], most: number)}
  <section class="min-w-0">
    <h3 class={headingClass}>
      <span>{t(cliffs ? "terrain.cliffType" : "terrain.tiles")}</span>
      <span>{t("terrain.tilesUsed", { used: ids.length, most })}</span>
    </h3>
    <div class="flex max-h-[300px] flex-col gap-0.5 overflow-auto">
      {#each ids as id, at (id)}
        {@const type = typeOf(id, cliffs)}
        {@const corners = cornersOf(id, cliffs)}
        <div class="flex items-center gap-1.5 rounded-ui bg-raised px-1.5 py-0.5">
          <span
            class="block h-6 w-6 shrink-0 rounded-ui bg-field"
            style="background-image: url('{iconUrl(type?.texture ?? '', mode)}'); background-size: {cliffs
              ? 'cover'
              : 'auto 400%'}"
          ></span>
          <span class="min-w-0 flex-1 truncate" title="{type?.name ?? id} · {id}">{type?.name ?? id}</span>
          <span class="font-mono text-mono text-faint" title={t("terrain.tileset.corners")}>{corners}</span>
          <button
            type="button"
            class="text-faint hover:text-normal disabled:opacity-30"
            aria-label={t("terrain.moveUp")}
            title={t("terrain.moveUp")}
            disabled={at === 0}
            onclick={() => edit && (edit = cliffs ? { ...edit, cliffs: shifted(ids, at, -1) } : { ...edit, tiles: shifted(ids, at, -1) })}
            ><ArrowUp size={13} /></button
          >
          <button
            type="button"
            class="text-faint hover:text-normal disabled:opacity-30"
            aria-label={t("terrain.moveDown")}
            title={t("terrain.moveDown")}
            disabled={at === ids.length - 1}
            onclick={() => edit && (edit = cliffs ? { ...edit, cliffs: shifted(ids, at, 1) } : { ...edit, tiles: shifted(ids, at, 1) })}
            ><ArrowDown size={13} /></button
          >
          <button
            type="button"
            class="text-faint hover:text-warning disabled:opacity-30"
            aria-label={t("terrain.takeOut")}
            title={t("terrain.takeOut")}
            disabled={ids.length === 1}
            onclick={() => edit && (edit = unlisted(edit, id, cliffs))}><X size={13} /></button
          >
        </div>
      {/each}
    </div>
    <select
      class="{boxClass} mt-1"
      aria-label={t(cliffs ? "terrain.tileset.addCliff" : "terrain.tileset.addTile")}
      value=""
      disabled={ids.length >= most}
      onchange={(event) => {
        const id = event.currentTarget.value;
        event.currentTarget.value = "";
        if (edit && id)
          edit = listed(edit, id, cliffs ? (view?.allCliffs.find((each) => each.id === id) ?? null) : null);
      }}
    >
      <option value="">{t(cliffs ? "terrain.tileset.addCliff" : "terrain.tileset.addTile")}</option>
      {#each cliffs ? adding.cliffs : adding.tiles as group (group.name)}
        <optgroup label={group.name}>
          {#each group.types as type (type.id)}<option value={type.id}>{type.name} · {type.id}</option>{/each}
        </optgroup>
      {/each}
    </select>
  </section>
{/snippet}

{#snippet replaced(cliffs: boolean, ids: string[], replace: Record<string, string>)}
  {#each Object.entries(replace).filter(([id]) => cornersOf(id, cliffs) > 0 && !ids.includes(id)) as [id, to] (id)}
    <label class="contents">
      <span class="truncate">{typeOf(id, cliffs)?.name ?? id}</span>
      <select
        class={boxClass}
        value={to}
        onchange={(event) => {
          const next = { ...replace, [id]: event.currentTarget.value };
          if (edit) edit = cliffs ? { ...edit, replaceCliffs: next } : { ...edit, replaceTiles: next };
        }}
      >
        {#each ids as each (each)}<option value={each}>{typeOf(each, cliffs)?.name ?? each}</option>{/each}
      </select>
    </label>
  {/each}
{/snippet}

<Dialog title={t("terrain.menu.tileset")} oncancel={onclose} large focus={false}>
  {#if view && edit}
    <div class="mb-2.5 flex flex-wrap items-center gap-2">
      <label class="flex items-center gap-2">
        {t("terrain.tileset.kind")}
        <select
          class="{boxClass} !w-auto"
          value={edit.tileset}
          onchange={(event) => edit && (edit = { ...edit, tileset: event.currentTarget.value })}
        >
          {#each view.tilesets as each (each.letter)}<option value={each.letter}>{each.name}</option>{/each}
        </select>
      </label>
      <button type="button" class={buttonClass} title={t("terrain.tileset.convertTitle")} onclick={() => edit && convert(edit.tileset)}
        >{t("terrain.tileset.convert")}</button
      >
    </div>
    <div class="grid grid-cols-2 gap-3">
      {@render list(false, edit.tiles, view.mostTiles)}
      {@render list(true, edit.cliffs, view.mostCliffs)}
    </div>
    {#if Object.keys(edit.replaceTiles).length + Object.keys(edit.replaceCliffs).length > 0}
    <div class="mt-2.5 grid grid-cols-[minmax(0,1fr)_1fr] items-center gap-x-3 gap-y-1">
      <h3 class="{headingClass} col-span-2 !mb-0">{t("terrain.tileset.replaced")}</h3>
      {@render replaced(false, edit.tiles, edit.replaceTiles)}
      {@render replaced(true, edit.cliffs, edit.replaceCliffs)}
    </div>
    {/if}
  {/if}
  {#if refused}<p class="mb-0 mt-2 text-warning">{refused}</p>{/if}
  {#snippet actions()}
    <DialogButton onclick={onclose}>{t("dialog.cancel")}</DialogButton>
    <DialogButton look="primary" disabled={busy || !edit} onclick={apply}>{t("terrain.apply")}</DialogButton>
  {/snippet}
</Dialog>
