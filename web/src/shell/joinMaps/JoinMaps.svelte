<script lang="ts">
/**
 * Pieces the terrain of several maps together in a new one: the maps are laid out on a stage, and the new map opens once it is made.
 * The maps themselves are only read.
 */
import { untrack } from "svelte";
import { errorText, inSystemDialog, isRefusal, joinRules, part } from "../../bridge/index.ts";
import {
  CheckRow,
  Choice,
  Dialog,
  DialogButton,
  type Icon,
  IconButton,
  icons,
  NumberRow,
  Row,
  Rows,
  Section,
  SelectRow,
  TextButton,
  t,
} from "../../controls/index.ts";
import { isSamePath } from "../recent.svelte.ts";
import type { EditorShell } from "../shell.svelte.ts";
import PieceStage from "./PieceStage.svelte";
import { allOf, mirrored, mostPlayable, partOf, turned, withPart } from "./pieces.ts";

let { shell }: { shell: EditorShell } = $props();

const messages = part("newMap");
const joining = untrack(() => shell.joining);
const { chosen, size } = $derived(joining);

/** The highest a map's ground can be raised: from the lowest cliff level to the highest. */
const levels = 14;
const languages = [
  { of: false, name: "JASS" },
  { of: true, name: "Lua" },
];
const parts: { of: "playable" | "whole"; name: string }[] = [
  { of: "playable", name: t("joinMaps.playable") },
  { of: "whole", name: t("joinMaps.whole") },
];
const blends = joinRules.blends.map((of) => ({
  of,
  name: of === 0 ? t("joinMaps.blend.none") : t("joinMaps.blend.tiles", { count: of }),
}));

let reading = $state(false);
let making = $state(false);
/** Where the map goes, and the path of one to add; null while the system's dialog asks for that. */
let path = $state<string | null>(null);
let source = $state<string | null>(null);
/** What went wrong, a line each. */
let problems = $state.raw<readonly string[]>([]);
/** What there is to know of the map that was made; null before that. */
let notes = $state.raw<readonly string[] | null>(null);

const busy = $derived(reading || making);
const close = () => (shell.dialog = null);
const cancel = () => !making && close();

const open = $derived(shell.map?.info.path ?? null);
const canAddOpen = $derived(
  open !== null && !joining.pieces.some(({ map }) => isSamePath(map.path, open)),
);
const wrong = $derived.by(() => {
  if (size?.tooLarge) return t("joinMaps.tooLarge", mostPlayable);
  return size?.tooSmall ? t("joinMaps.tooSmall") : "";
});
const ready = $derived(!busy && size !== null && !wrong && path?.trim() !== "");

/** Adds maps one after the other, and says which could not be read. */
async function add(paths: readonly string[]): Promise<void> {
  if (busy) return;
  reading = true;
  problems = [];
  try {
    for (const each of paths) {
      try {
        await joining.add(each);
      } catch (error) {
        problems = [...problems, errorText(error)];
      }
    }
  } finally {
    reading = false;
  }
}

async function ask(folder: boolean): Promise<void> {
  if (busy) return;
  problems = [];
  try {
    const paths = await inSystemDialog(() => messages.askPieces({ folder }));
    if (paths) await add(paths);
  } catch (error) {
    if (isRefusal(error, "noDialogs")) source ??= "";
    else problems = [errorText(error)];
  }
}

async function addTyped(): Promise<void> {
  const typed = source?.trim();
  if (!typed) return;
  await add([typed]);
  if (problems.length === 0) source = "";
}

async function make(): Promise<void> {
  if (!ready) return;
  making = true;
  problems = [];
  try {
    let told: readonly string[] = [];
    let done = false;
    await shell.session.openMade(async () => {
      const joins = () => messages.join({ ...joining.args, path: path?.trim() ?? null });
      const made = await (path === null ? inSystemDialog(joins) : joins());
      if (!made) return null;
      told = made.notes;
      done = true;
      return made.path;
    });
    if (!done) return;
    joining.clear();
    if (told.length > 0) notes = told;
    else close();
  } catch (error) {
    if (isRefusal(error, "noDialogs")) path = "";
    else problems = [errorText(error)];
  } finally {
    making = false;
  }
}
</script>

{#snippet tool(name: string, icon: Icon, run: () => unknown, can = true)}
  <IconButton {name} {icon} size={16} class="rounded-ui p-1.5" disabled={busy || !chosen || !can} onclick={run} />
{/snippet}

{#snippet typed(label: string, value: string, oninput: (value: string) => void, onenter: () => unknown)}
  <label>
    {label}
    <input
      class="mt-1 w-full rounded-ui border border-transparent bg-field px-2 py-1 font-mono text-mono text-normal outline-none focus:border-accent"
      spellcheck="false"
      {value}
      oninput={(event) => oninput(event.currentTarget.value)}
      onkeydown={(event) => event.key === "Enter" && void onenter()}
    />
  </label>
{/snippet}

{#if notes}
  <Dialog title={t("joinMaps.done")} oncancel={close} leave={t("dialog.close")}>
    <ul class="m-0 flex list-none flex-col gap-2 p-0 wrap-anywhere">
      {#each notes as note (note)}<li>{note}</li>{/each}
    </ul>
  </Dialog>
{:else}
  <Dialog title={t("joinMaps.title")} oncancel={cancel} busy={making} focus={false} stage>
    <div class="grid h-full min-h-0 grid-cols-[minmax(0,1fr)_248px] gap-3">
      <div class="flex min-h-0 flex-col gap-2">
        <div class="flex flex-wrap items-center gap-1.5">
          <TextButton disabled={busy} onclick={() => ask(false)}><icons.plus size={13} />{t("joinMaps.add")}</TextButton>
          <TextButton disabled={busy} onclick={() => ask(true)}><icons.folderPlus size={13} />{t("joinMaps.addFolder")}</TextButton>
          {#if canAddOpen && open}
            <TextButton disabled={busy} onclick={() => add([open])}><icons.map size={13} />{t("joinMaps.addOpen")}</TextButton>
          {/if}
          <div class="ml-auto flex" role="group" aria-label={t("joinMaps.tools")}>
            {@render tool(t("terrain.turnLeft"), icons.rotateLeft, () => chosen && joining.set(turned(chosen, 1)))}
            {@render tool(t("terrain.turnRight"), icons.rotateRight, () => chosen && joining.set(turned(chosen, -1)))}
            {@render tool(t("terrain.mirrorX"), icons.mirrorX, () => chosen && joining.set(mirrored(chosen)))}
            {@render tool(t("joinMaps.up"), icons.arrowUp, () => joining.go(1), joining.canGo(1))}
            {@render tool(t("joinMaps.down"), icons.arrowDown, () => joining.go(-1), joining.canGo(-1))}
            {@render tool(t("terrain.duplicate"), icons.duplicate, joining.duplicate)}
            {@render tool(t("joinMaps.remove"), icons.trash, joining.remove)}
          </div>
        </div>
        <div class="relative min-h-0 flex-1">
          <PieceStage {joining} disabled={busy} />
          {#if joining.pieces.length === 0}
            <p class="pointer-events-none absolute inset-0 m-0 grid place-items-center text-muted">
              {reading ? t("joinMaps.reading") : t("joinMaps.empty")}
            </p>
          {/if}
        </div>
      </div>

      <div class="flex min-h-0 flex-col gap-4 overflow-auto">
        <Section title={t("joinMaps.maps")}>
          <!-- As they lie: the top one first. -->
          <div class="flex flex-col">
            {#each joining.pieces.toReversed() as { id, map } (id)}
              <button
                type="button"
                class="truncate rounded-ui px-1.5 py-0.5 text-left {id === chosen?.id
                  ? 'bg-selection text-normal'
                  : 'text-soft hover:bg-hover hover:text-normal'}"
                title={map.path}
                aria-pressed={id === chosen?.id}
                onclick={() => (joining.chosenId = id)}
              >
                {map.name}
              </button>
            {:else}
              <span class="text-faint">{t("joinMaps.none")}</span>
            {/each}
          </div>
        </Section>

        {#if chosen}
          <Section title={chosen.map.title || chosen.map.name}>
            <div class="mb-1.5">
              <Choice
                label={t("joinMaps.part")}
                options={parts}
                bind:value={
                  () => partOf(chosen),
                  (picked) => joining.set(withPart(chosen, picked === "whole" ? allOf(chosen.map) : chosen.map.playable))
                }
              />
            </div>
            <Rows>
              <NumberRow
                label={t("joinMaps.levels")}
                value={chosen.levels}
                least={-levels}
                most={levels}
                whole
                onset={(levels) => joining.set({ ...chosen, levels })}
              />
            </Rows>
          </Section>
        {/if}

        <Section title={t("joinMaps.made")}>
          <Rows>
            {#if joining.tilesets.length > 1}
              <SelectRow
                label={t("newMap.tileset")}
                value={joining.tileset}
                options={joining.tilesets.map(({ letter, name }) => ({ of: letter, name }))}
                onpick={(letter) => (joining.picked = letter)}
              />
            {/if}
            <SelectRow
              label={t("joinMaps.blend")}
              value={joining.blend}
              options={blends}
              onpick={(tiles) => (joining.blend = tiles)}
            />
            <Row label={t("joinMaps.script")}>
              <Choice label={t("newMap.language")} options={languages} bind:value={joining.lua} />
            </Row>
          </Rows>
          <div class="mt-2">
            <CheckRow name={t("joinMaps.doodads")} on={joining.doodads} onchange={(on) => (joining.doodads = on)} />
          </div>
        </Section>

        <div class="mt-auto flex flex-col gap-2">
          {#if source !== null}
            {@render typed(t("joinMaps.source"), source, (value) => (source = value), addTyped)}
          {/if}
          {#if path !== null}
            {@render typed(t("newMap.path"), path, (value) => (path = value), make)}
          {/if}
          {#if size}
            <p class="m-0 text-muted" role="status">
              {t("joinMaps.size", { width: size.width, height: size.height })}<br />
              {t("newMap.playable", size.playable)}
            </p>
          {/if}
          {#if wrong}<p class="m-0 text-warning">{wrong}</p>{/if}
          {#each problems as problem (problem)}
            <p class="m-0 wrap-anywhere text-warning" role="alert">{problem}</p>
          {/each}
          <p class="m-0 text-faint">{t("joinMaps.hint")}</p>
        </div>
      </div>
    </div>
    {#snippet actions()}
      <DialogButton look="primary" disabled={!ready} onclick={make}>
        {making ? t("newMap.making") : t("newMap.make")}
      </DialogButton>
    {/snippet}
  </Dialog>
{/if}
