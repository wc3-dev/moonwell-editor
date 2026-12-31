<script lang="ts">
/**
 * One of the map's tiles or cliff types made another, or the placed things of a type: on the whole map, or in what is chosen. The
 * two can be swapped too (one window for all of them: mdlsvensson, 2026-12-26).
 */
import { part, type ThingKind } from "../../bridge/index.ts";
import { CheckRow, Choice, onlyIn, Row, Rows, SelectRow, t, tCount } from "../../controls/index.ts";
import { kindLooks, type ObjectLists } from "../../lists/index.ts";
import { objectKindOf } from "../looks.ts";
import { type TypeList, typesOf, usesIn } from "../mapSettings/tilesetPlan.ts";
import TypePick from "../parts/TypePick.svelte";
import type { TerrainEditor } from "../terrain.svelte.ts";
import { randomOf } from "../types.ts";
import { Asking } from "./asking.svelte.ts";
import EditDialog from "./EditDialog.svelte";

type Props = { editor: TerrainEditor; lists: ObjectLists; onclose: () => void };

let { editor, lists, onclose }: Props = $props();

const messages = part("terrain");

const whats: { of: TypeList | ThingKind; name: string }[] = [
  { of: "tiles", name: t("terrain.tiles") },
  { of: "cliffs", name: t("terrain.tileset.cliffs") },
  ...(["unit", "item", "destructable", "doodad"] as const).map((of) => ({
    of,
    name: kindLooks[of].name,
  })),
];

const { chosen, drawn, mode, offers } = $derived(editor);
// svelte-ignore state_referenced_locally
const asking = new Asking(drawn);

// It begins with the type of what is chosen.
// svelte-ignore state_referenced_locally
const first = chosen.things.find(({ kind }) => kind !== "startLocation");
let what = $state<TypeList | ThingKind>(first?.kind ?? "tiles");
/** What was picked of each, by what it is of. */
let picked = $state.raw<Partial<Record<TypeList | ThingKind, { from: string; to: string }>>>(
  first ? { [first.kind]: { from: first.typeId, to: "" } } : {},
);
let swap = $state(false);
let vary = $state(false);
let inArea = $state(true);
// svelte-ignore state_referenced_locally
let among = $state(chosen.things.length > 1);

/** The list of the tileset's that it is about; null for things. */
const list = $derived(what === "tiles" || what === "cliffs" ? what : null);
const kind = $derived(what === "tiles" || what === "cliffs" ? null : what);
const objects = $derived((kind && objectKindOf(kind)) ?? "unit");

const view = $derived(list && offers.tileset.get({ mode }));
/** The tiles or cliff types the map lists. */
const types = $derived.by(() => {
  if (!view || !list) return [];
  const all = typesOf(view, list);
  return [...usesIn(view, list)].map(([id, corners]) => ({
    of: id,
    name: `${all.get(id)?.name ?? id} · ${tCount("terrain.corners", corners)}`,
    badge: onlyIn(all.get(id)?.modes ?? []),
  }));
});

const from = $derived.by(() => {
  const id = picked[what]?.from ?? "";
  return kind || types.some(({ of }) => of === id) ? id : (types[0]?.of ?? "");
});
const to = $derived.by(() => {
  const id = picked[what]?.to ?? "";
  if (kind || types.some(({ of }) => of === id)) return id;
  return types.find(({ of }) => of !== from)?.of ?? "";
});
const pick = (types: { from?: string; to?: string }) => {
  picked = { ...picked, [what]: { from, to, ...types } };
};

/** How many things of the type there are among those looked at. */
const count = $derived(
  [...(among ? chosen.things : drawn.things.values())].filter(
    (thing) => thing.kind === kind && thing.typeId === from,
  ).length,
);

function replace(): Promise<boolean> {
  if (kind) {
    const numbers = among ? chosen.numbers : null;
    return asking.send(
      () => messages.replaceThings({ kind, from, to, swap, vary, numbers }),
      (things) => tCount("terrain.changedThings", things),
    );
  }
  const area = inArea ? chosen.area : null;
  return asking.send(
    () => messages.replaceTiles({ from, to, cliffs: list === "cliffs", swap, area }),
    (corners) => tCount("terrain.changedCorners", corners),
  );
}
</script>

<EditDialog
  title={t("terrain.replace.title")}
  {asking}
  problem={kind ? lists.problem(objects) : offers.tileset.problem({ mode })}
  action={{
    name: t("terrain.replace.do"),
    ready: from !== "" && to !== "" && from !== to,
    run: replace,
  }}
  {onclose}
>
  <div class="flex flex-col gap-2.5">
    <Choice label={t("terrain.type")} options={whats} bind:value={what} />
    <Rows>
      {#if kind}
        <Row label={t("terrain.replace.from")}>
          <TypePick
            {lists}
            label={t("terrain.replace.from")}
            kind={objects}
            value={from}
            others={randomOf(kind)}
            onpick={(from) => pick({ from })}
          />
        </Row>
        <Row label={t("terrain.replace.to")}>
          <TypePick
            {lists}
            label={t("terrain.replace.to")}
            kind={objects}
            value={to}
            others={randomOf(kind)}
            onpick={(to) => pick({ to })}
          />
        </Row>
      {:else}
        <SelectRow
          label={t("terrain.replace.from")}
          options={types}
          value={from}
          onpick={(from) => pick({ from })}
        />
        <SelectRow
          label={t("terrain.replace.to")}
          options={types}
          value={to}
          onpick={(to) => pick({ to })}
        />
      {/if}
    </Rows>
    {#if kind && from}<p class="m-0 text-faint">{tCount("terrain.replace.count", count)}</p>{/if}
    <div class="flex flex-col gap-1">
      <CheckRow name={t("terrain.replace.swap")} on={swap} onchange={(on) => (swap = on)} />
      {#if kind === "doodad" || kind === "destructable"}
        <CheckRow name={t("terrain.replace.vary")} on={vary} onchange={(on) => (vary = on)} />
      {/if}
      {#if kind && chosen.things.length > 0}
        <CheckRow name={t("terrain.replace.among")} on={among} onchange={(on) => (among = on)} />
      {:else if list && chosen.area}
        <CheckRow name={t("terrain.inArea")} on={inArea} onchange={(on) => (inArea = on)} />
      {/if}
    </div>
  </div>
</EditDialog>
