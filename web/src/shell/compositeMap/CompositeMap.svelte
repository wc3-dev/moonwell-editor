<script lang="ts">
/**
 * Pieces the terrain of several maps together in a new one, which opens once it is made, or adds it to the open map. The maps are
 * laid out on a stage, and are themselves only read.
 */
import { untrack } from "svelte";
import {
  compositeMapRules,
  errorText,
  inSystemDialog,
  isRefusal,
  type PieceMap,
  part,
} from "../../bridge/index.ts";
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
  sizeText,
  TextButton,
  t,
  tCount,
} from "../../controls/index.ts";
import { isSamePath } from "../recent.svelte.ts";
import type { EditorShell } from "../shell.svelte.ts";
import PieceStage from "./PieceStage.svelte";
import { allOf, mirrored, openId, partOf, turned, withPart } from "./pieces.ts";

type Props = {
  shell: EditorShell;
  /** Adds the others to the open map, in the place of making a new one (the Tools menu). */
  toOpen?: boolean;
};

let { shell, toOpen = false }: Props = $props();

const messages = part("newMap");
const composite = untrack(() => (toOpen ? shell.openComposite : shell.composite));
const { chosen, other, size } = $derived(composite);

/** The highest a map's ground can be raised: from the lowest cliff level to the highest. */
const levels = 14;
const languages = [
  { of: false, name: "JASS" },
  { of: true, name: "Lua" },
];
const parts: { of: "playable" | "whole"; name: string }[] = [
  { of: "playable", name: t("compositeMap.playable") },
  { of: "whole", name: t("compositeMap.whole") },
];
const blends = compositeMapRules.blends.map((of) => ({
  of,
  name: of === 0 ? t("compositeMap.blend.none") : t("compositeMap.blend.tiles", { count: of }),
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
/** The maps that were just added and are shown with files of their own, while the user is asked whether those come along. */
let asking = $state.raw<readonly PieceMap[]>([]);

const busy = $derived(reading || making);
const close = () => (shell.dialog = null);
const cancel = () => !making && close();

const open = $derived(shell.map?.info.path ?? null);
const filesOf = ({ imports, importsSize }: PieceMap) =>
  tCount("compositeMap.files", imports, { size: sizeText(importsSize) });
const canAddOpen = $derived(
  open !== null && !composite.pieces.some(({ map }) => isSamePath(map.path, open)),
);
const wrong = $derived.by(() => {
  if (size?.tooLarge) return t("compositeMap.tooLarge", size.most);
  return size?.tooSmall ? t("compositeMap.tooSmall") : "";
});
const ready = $derived(!busy && composite.others.length > 0 && !wrong && path?.trim() !== "");

/** Lays the open map, which can be another one than when the dialog was closed. */
async function layOpen(): Promise<void> {
  if (!shell.compositeMaker) return;
  reading = true;
  try {
    composite.layOpen(await shell.compositeMaker.look());
  } catch (error) {
    problems = [errorText(error)];
  } finally {
    reading = false;
  }
}
if (untrack(() => toOpen)) void layOpen();

/** Adds maps one after the other, and says which could not be read. */
async function add(paths: readonly string[]): Promise<void> {
  if (busy) return;
  reading = true;
  problems = [];
  const known = composite.others.map(({ map }) => map.path);
  const isNew = ({ path }: PieceMap) => !known.some((each) => isSamePath(each, path));
  const added: PieceMap[] = [];
  try {
    for (const each of paths) {
      try {
        added.push(await composite.add(each));
      } catch (error) {
        problems = [...problems, errorText(error)];
      }
    }
  } finally {
    reading = false;
  }
  // Another piece of a map does as the one before it.
  for (const { path } of added) {
    const before = composite.others.find(({ map }) => isSamePath(map.path, path));
    if (before) composite.bring([path], before.imports);
  }
  asking = added.filter((map) => isNew(map) && map.imports > 0);
}

function answer(imports: boolean): void {
  composite.bring(
    asking.map(({ path }) => path),
    imports,
  );
  asking = [];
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

async function addToOpen(): Promise<void> {
  if (!ready || !shell.compositeMaker) return;
  making = true;
  problems = [];
  try {
    const told = await shell.compositeMaker.make(composite.argsForOpen);
    composite.clear();
    if (told.length > 0) notes = told;
    else {
      close();
      shell.say(t("compositeMap.done"));
    }
  } catch (error) {
    problems = [errorText(error)];
  } finally {
    making = false;
  }
}

async function make(): Promise<void> {
  if (!ready) return;
  making = true;
  problems = [];
  try {
    let told: readonly string[] = [];
    let done = false;
    await shell.session.openMade(async () => {
      const makes = () => messages.composite({ ...composite.args, path: path?.trim() ?? null });
      const made = await (path === null ? inSystemDialog(makes) : makes());
      if (!made) return null;
      told = made.notes;
      done = true;
      return made.path;
    });
    if (!done) return;
    composite.clear();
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
  <IconButton {name} {icon} size={16} class="rounded-ui p-1.5" disabled={busy || !other || !can} onclick={run} />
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
  <Dialog title={t("compositeMap.done")} oncancel={close} leave={t("dialog.close")}>
    <ul class="m-0 flex list-none flex-col gap-2 p-0 wrap-anywhere">
      {#each notes as note (note)}<li>{note}</li>{/each}
    </ul>
  </Dialog>
{:else}
  <Dialog title={t("compositeMap.title")} oncancel={cancel} busy={making} focus={false} stage>
    <div class="grid h-full min-h-0 grid-cols-[minmax(0,1fr)_248px] gap-3">
      <div class="flex min-h-0 flex-col gap-2">
        <div class="flex flex-wrap items-center gap-1.5">
          <TextButton disabled={busy} onclick={() => ask(false)}><icons.plus size={13} />{t("compositeMap.add")}</TextButton>
          <TextButton disabled={busy} onclick={() => ask(true)}><icons.folderPlus size={13} />{t("compositeMap.addFolder")}</TextButton>
          {#if canAddOpen && open}
            <TextButton disabled={busy} onclick={() => add([open])}><icons.map size={13} />{t("compositeMap.addOpen")}</TextButton>
          {/if}
          <div class="ml-auto flex" role="group" aria-label={t("compositeMap.tools")}>
            {@render tool(t("terrain.turnLeft"), icons.rotateLeft, () => other && composite.set(turned(other, 1)))}
            {@render tool(t("terrain.turnRight"), icons.rotateRight, () => other && composite.set(turned(other, -1)))}
            {@render tool(t("terrain.mirrorX"), icons.mirrorX, () => other && composite.set(mirrored(other)))}
            {@render tool(t("compositeMap.up"), icons.arrowUp, () => composite.go(1), composite.canGo(1))}
            {@render tool(t("compositeMap.down"), icons.arrowDown, () => composite.go(-1), composite.canGo(-1))}
            {@render tool(t("terrain.duplicate"), icons.duplicate, composite.duplicate)}
            {@render tool(t("compositeMap.remove"), icons.trash, composite.remove)}
          </div>
        </div>
        <div class="relative min-h-0 flex-1">
          <PieceStage {composite} disabled={busy} />
          {#if composite.pieces.length === 0}
            <p class="pointer-events-none absolute inset-0 m-0 grid place-items-center text-muted">
              {reading ? t("compositeMap.reading") : t("compositeMap.empty")}
            </p>
          {/if}
        </div>
      </div>

      <div class="flex min-h-0 flex-col gap-4 overflow-auto">
        <Section title={t("compositeMap.maps")}>
          <!-- As they lie: the top one first. -->
          <div class="flex flex-col">
            {#each composite.pieces.toReversed() as { id, map } (id)}
              <button
                type="button"
                class="truncate rounded-ui px-1.5 py-0.5 text-left {id === chosen?.id
                  ? 'bg-selection text-normal'
                  : 'text-soft hover:bg-hover hover:text-normal'}"
                title={map.path}
                aria-pressed={id === chosen?.id}
                onclick={() => (composite.chosenId = id)}
              >
                {map.name}
                {#if id === openId}<span class="text-faint">{t("compositeMap.open")}</span>{/if}
              </button>
            {:else}
              <span class="text-faint">{t("compositeMap.none")}</span>
            {/each}
          </div>
        </Section>

        {#if other}
          <Section title={other.map.title || other.map.name}>
            <div class="mb-1.5">
              <Choice
                label={t("compositeMap.part")}
                options={parts}
                bind:value={
                  () => partOf(other),
                  (picked) => composite.set(withPart(other, picked === "whole" ? allOf(other.map) : other.map.playable))
                }
              />
            </div>
            <Rows>
              <NumberRow
                label={t("compositeMap.levels")}
                value={other.levels}
                least={-levels}
                most={levels}
                whole
                onset={(levels) => composite.set({ ...other, levels })}
              />
            </Rows>
            {#if other.map.imports}
              <div class="mt-2 flex items-center justify-between gap-2">
                <CheckRow
                  name={t("compositeMap.imports")}
                  on={other.imports}
                  onchange={(on) => composite.bring([other.map.path], on)}
                />
                <span class="text-faint">{filesOf(other.map)}</span>
              </div>
            {/if}
          </Section>
        {/if}

        <Section title={toOpen ? t("compositeMap.options") : t("compositeMap.made")}>
          <Rows>
            {#if !toOpen && composite.tilesets.length > 1}
              <SelectRow
                label={t("newMap.tileset")}
                value={composite.tileset}
                options={composite.tilesets.map(({ letter, name }) => ({ of: letter, name }))}
                onpick={(letter) => (composite.picked = letter)}
              />
            {/if}
            <SelectRow
              label={t("compositeMap.blend")}
              value={composite.blend}
              options={blends}
              onpick={(tiles) => (composite.blend = tiles)}
            />
            {#if !toOpen}
              <Row label={t("compositeMap.script")}>
                <Choice label={t("newMap.language")} options={languages} bind:value={composite.lua} />
              </Row>
            {/if}
          </Rows>
          <div class="mt-2">
            <CheckRow name={t("compositeMap.doodads")} on={composite.doodads} onchange={(on) => (composite.doodads = on)} />
          </div>
        </Section>

        <div class="mt-auto flex flex-col gap-2">
          {#if source !== null}
            {@render typed(t("compositeMap.source"), source, (value) => (source = value), addTyped)}
          {/if}
          {#if path !== null}
            {@render typed(t("newMap.path"), path, (value) => (path = value), make)}
          {/if}
          {#if size}
            <p class="m-0 text-muted" role="status">
              {t("compositeMap.size", { width: size.width, height: size.height })}<br />
              {t("newMap.playable", size.playable)}
            </p>
          {/if}
          {#if wrong}<p class="m-0 text-warning">{wrong}</p>{/if}
          {#each problems as problem (problem)}
            <p class="m-0 wrap-anywhere text-warning" role="alert">{problem}</p>
          {/each}
          <p class="m-0 text-faint">{t("compositeMap.hint")}</p>
        </div>
      </div>
    </div>
    {#snippet actions()}
      {#if toOpen}
        <DialogButton look="primary" disabled={!ready} onclick={addToOpen}>
          {making ? t("compositeMap.making") : t("compositeMap.make")}
        </DialogButton>
      {:else}
        <DialogButton look="primary" disabled={!ready} onclick={make}>
          {making ? t("newMap.making") : t("newMap.make")}
        </DialogButton>
      {/if}
    {/snippet}
  </Dialog>
{/if}

{#if asking.length > 0}
  <Dialog title={t("compositeMap.imports")} oncancel={() => answer(false)} leave={t("compositeMap.imports.leave")}>
    <p class="mt-0 mb-2">{t("compositeMap.imports.ask")}</p>
    <ul class="m-0 mb-2 flex list-none flex-col gap-1 p-0 wrap-anywhere">
      {#each asking as map (map.path)}
        <li><span class="text-normal">{map.name}</span> <span class="text-muted">{filesOf(map)}</span></li>
      {/each}
    </ul>
    <p class="m-0">{t("compositeMap.imports.without")}</p>
    {#snippet actions()}
      <DialogButton look="primary" onclick={() => answer(true)}>{t("compositeMap.imports.bring")}</DialogButton>
    {/snippet}
  </Dialog>
{/if}
