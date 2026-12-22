<script lang="ts">
/**
 * The map's item tables, which placed things can drop from, or its random groups, whose lines the game picks from when
 * it starts: added, named, changed and removed, all as one undo step.
 */
import Plus from "@lucide/svelte/icons/plus";
import X from "@lucide/svelte/icons/x";
import type { Kind } from "../../api.ts";
import { terrainSetTables, terrainTables } from "../../api.ts";
import type { MapTables, RandomGroup } from "../../bridge.gen.ts";
import { errorText } from "../../errors.ts";
import { type TextKey, t } from "../../text.ts";
import Dialog from "../../ui/Dialog.svelte";
import DialogButton from "../../ui/DialogButton.svelte";
import { boxClass, buttonClass } from "../dock.ts";
import TypePick from "../TypePick.svelte";
import { randomCreeps, randomItems } from "../types.ts";
import DropsEditor from "./DropsEditor.svelte";

type Props = {
  what: "items" | "groups";
  /** Runs an edit after those asked before it. */
  queued: <T>(run: () => Promise<T>) => Promise<T>;
  onclose: () => void;
};

let { what, queued, onclose }: Props = $props();

let tables = $state<MapTables | null>(null);
let at = $state(0);
let refused = $state("");
let busy = $state(false);

$effect(() => {
  terrainTables().then(
    (read) => (tables = read),
    (error) => (refused = errorText(error)),
  );
});

const list = $derived((what === "items" ? tables?.items : tables?.groups) ?? []);
const table = $derived(what === "items" ? tables?.items[at] : undefined);
const group = $derived(what === "groups" ? tables?.groups[at] : undefined);
const over = $derived((group?.lines ?? []).reduce((sum, line) => sum + line.percent, 0));

const positions: { position: string; key: TextKey; kind: Kind }[] = [
  { position: "Unit", key: "mapView.layer.units", kind: "unit" },
  { position: "Building", key: "terrain.buildings", kind: "unit" },
  { position: "Item", key: "mapView.layer.items", kind: "item" },
];

function add(): void {
  if (!tables) return;
  const number = list.reduce((most, each) => Math.max(most, each.number), -1) + 1;
  const name = t(what === "items" ? "terrain.tables.newTable" : "terrain.tables.newGroup", {
    number: number + 1,
  });
  if (what === "items") tables.items.push({ number, name, sets: [] });
  else
    tables.groups.push({ number, name, positions: ["Unit"], lines: [{ percent: 100, ids: [""] }] });
  at = list.length - 1;
}

function remove(): void {
  if (what === "items") tables?.items.splice(at, 1);
  else tables?.groups.splice(at, 1);
  at = Math.max(0, at - 1);
}

function addPosition(to: RandomGroup): void {
  to.positions.push("Unit");
  for (const line of to.lines) line.ids.push("");
}

function removePosition(from: RandomGroup, position: number): void {
  from.positions.splice(position, 1);
  for (const line of from.lines) line.ids.splice(position, 1);
}

async function apply(): Promise<void> {
  const next = $state.snapshot(tables);
  if (!next) return;
  busy = true;
  refused = "";
  try {
    await queued(() => terrainSetTables(next));
    onclose();
  } catch (error) {
    refused = errorText(error);
  } finally {
    busy = false;
  }
}
</script>

<Dialog
  title={t(what === "items" ? "terrain.menu.itemTables" : "terrain.menu.randomGroups")}
  oncancel={onclose}
  large
  focus={false}
>
  <div class="grid grid-cols-[190px_minmax(0,1fr)] gap-3">
    <div class="flex min-w-0 flex-col gap-1">
      <div class="flex max-h-[380px] min-h-[120px] flex-col overflow-auto rounded-ui bg-field p-1" role="listbox" aria-label={t("terrain.tables.list")}>
        {#each list as each, index (index)}
          <button
            type="button"
            role="option"
            aria-selected={index === at}
            class="truncate rounded-ui px-1.5 py-0.5 text-left {index === at ? 'bg-selection text-normal' : 'hover:bg-hover'}"
            onclick={() => (at = index)}>{each.name || each.number}</button
          >
        {/each}
      </div>
      <div class="flex gap-1">
        <button type="button" class="{buttonClass} flex items-center gap-1" disabled={!tables} onclick={add}
          ><Plus size={12} />{t("terrain.tables.add")}</button
        >
        <button type="button" class={buttonClass} disabled={list.length === 0} onclick={remove}
          >{t("mapView.menu.remove")}</button
        >
      </div>
    </div>
    <div class="min-w-0">
      {#if table}
        <label class="mb-2 grid grid-cols-[72px_minmax(0,1fr)] items-center gap-2"
          >{t("terrain.markName")}<input class={boxClass} bind:value={table.name} /></label
        >
        <DropsEditor sets={table.sets} onset={(sets) => (table.sets = sets)} />
      {:else if group}
        <label class="mb-2 grid grid-cols-[72px_minmax(0,1fr)] items-center gap-2"
          >{t("terrain.markName")}<input class={boxClass} bind:value={group.name} /></label
        >
        <div class="overflow-x-auto">
          <table class="border-separate border-spacing-1">
            <thead>
              <tr>
                <th class="w-16 text-left text-small font-normal text-faint">{t("terrain.chance")}</th>
                {#each group.positions as position, column (column)}
                  <th class="min-w-[170px] text-left font-normal">
                    <span class="flex items-center gap-1">
                      <select
                        class={boxClass}
                        aria-label={t("terrain.tables.position", { number: column + 1 })}
                        value={position}
                        onchange={(event) => {
                          group.positions[column] = event.currentTarget.value;
                          for (const line of group.lines) line.ids[column] = "";
                        }}
                      >
                        {#each positions as each (each.position)}<option value={each.position}>{t(each.key)}</option>{/each}
                      </select>
                      <button
                        type="button"
                        class="text-faint hover:text-warning disabled:opacity-30"
                        aria-label={t("terrain.takeOut")}
                        title={t("terrain.takeOut")}
                        disabled={group.positions.length === 1}
                        onclick={() => removePosition(group, column)}><X size={13} /></button
                      >
                    </span>
                  </th>
                {/each}
              </tr>
            </thead>
            <tbody>
              {#each group.lines as line, row (row)}
                <tr>
                  <td>
                    <input
                      type="number"
                      class="{boxClass} font-mono text-mono"
                      min="0"
                      max="100"
                      aria-label={t("terrain.chance")}
                      bind:value={line.percent}
                    />
                  </td>
                  {#each group.positions as position, column (column)}
                    <td>
                      <TypePick
                        kinds={[position === "Item" ? "item" : "unit"]}
                        others={position === "Item" ? randomItems : position === "Unit" ? randomCreeps : []}
                        value={line.ids[column] ?? ""}
                        none={t("terrain.nothing")}
                        label={t("terrain.type")}
                        onpick={(id) => (line.ids[column] = id)}
                      />
                    </td>
                  {/each}
                  <td>
                    <button
                      type="button"
                      class="text-faint hover:text-warning"
                      aria-label={t("terrain.takeOut")}
                      title={t("terrain.takeOut")}
                      onclick={() => group.lines.splice(row, 1)}><X size={13} /></button
                    >
                  </td>
                </tr>
              {/each}
            </tbody>
          </table>
        </div>
        <div class="mt-1 flex items-center gap-1">
          <button
            type="button"
            class={buttonClass}
            onclick={() =>
              group.lines.push({ percent: Math.max(100 - over, 0), ids: group.positions.map(() => "") })}
            >{t("terrain.tables.addLine")}</button
          >
          <button type="button" class={buttonClass} onclick={() => addPosition(group)}
            >{t("terrain.tables.addPosition")}</button
          >
          <span class="ml-auto text-small {over > 100 ? 'text-warning' : 'text-faint'}"
            >{over > 100
              ? t("terrain.chanceOver", { over: over - 100 })
              : t("terrain.chanceLeft", { left: 100 - over })}</span
          >
        </div>
      {:else if tables}
        <p class="m-0 text-faint">{t(what === "items" ? "terrain.tables.noTables" : "terrain.tables.noGroups")}</p>
      {/if}
    </div>
  </div>
  {#if refused}<p class="mb-0 mt-2 text-warning">{refused}</p>{/if}
  {#snippet actions()}
    <DialogButton onclick={onclose}>{t("dialog.cancel")}</DialogButton>
    <DialogButton look="primary" disabled={busy || !tables} onclick={apply}>{t("terrain.apply")}</DialogButton>
  {/snippet}
</Dialog>
