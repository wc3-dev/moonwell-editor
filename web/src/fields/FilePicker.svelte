<script lang="ts">
/**
 * Picks an icon, another picture, a model or music of the map's own or of the game's (mdlsvensson, 2026-10-27): a button that opens a
 * search of them, the map's first, the pictures as a grid and the models as a list beside one of them turning. A field with a list of models gets the
 * one picked in place of its first, and keeps the others. Any other path is typed in the box.
 */
import { errorText, type FieldView, part } from "../bridge/index.ts";
import { editorIcons, IconButton, icons, Popover, t } from "../controls/index.ts";
import { Picture } from "../lists/index.ts";
import { ModelPreview } from "../modelPreview/index.ts";
import { settings } from "../settings/index.ts";
import {
  asVariations,
  buttonsFirst,
  byList,
  hasVariations,
  mapPaths,
  modelFile,
  modelsFor,
  type Pickable,
  pathKey,
  searchPaths,
  valueKey,
} from "./files.ts";
import type { FieldPanel } from "./panel.svelte.ts";

type Props = {
  panel: FieldPanel;
  field: FieldView;
  kind: Pickable;
  onpick: (value: string) => void;
};

let { panel, field, kind, onpick }: Props = $props();

let button = $state<HTMLButtonElement>();
let box = $state<HTMLInputElement>();
let open = $state(false);
let text = $state("");
/** What there is to pick, once it is there. A file of the map's that takes the place of one of the game's is only the map's. */
let paths = $state.raw<{ map: string[]; game: string[] } | null>(null);
let problem = $state("");
/** The model last under the mouse, which stays in the preview when the mouse leaves the list (mdlsvensson, 2026-10-29). */
let pointed = $state<string | null>(null);
/** In a low window the list is as high as there is room under the box to search in. */
const listHeight = "max-h-[min(300px,calc(var(--panel-room)_-_52px))]";

const isPicture = $derived(kind === "icon" || kind === "texture");
const looks = $derived(
  {
    icon: { name: t("files.pickIcon"), search: t("files.searchIcons"), icon: icons.image },
    texture: { name: t("files.pickPicture"), search: t("files.searchPictures"), icon: icons.image },
    model: {
      name: t("files.pickModel"),
      search: t("files.searchModels"),
      icon: editorIcons.objectManager,
    },
    music: { name: t("files.pickMusic"), search: t("files.searchMusic"), icon: icons.music },
  }[kind],
);
const values = $derived(
  (field.meta === "modelList" ? field.value.split(",") : [field.value]).map((path) => path.trim()),
);
const has = (path: string) =>
  values.some((value) => valueKey(value, kind) === valueKey(path, kind));
const order = $derived.by(() => {
  if (kind === "icon") return byList(panel.kindIcons);
  return panel.kind ? modelsFor(panel.kind, field) : () => 0;
});
const fields = $derived(panel.object?.fields ?? []);
/** The same by the paths that the field gets. */
const offered = $derived.by(() => {
  if (!paths || !hasVariations(field, fields)) return paths;
  const { map, game } = paths;
  const named = asVariations([...map, ...game]);
  const own = new Map(map.map((path) => [pathKey(named(path)), named(path)]));
  const others = new Map(game.map((path) => [pathKey(named(path)), named(path)]));
  for (const key of own.keys()) others.delete(key);
  return { map: [...own.values()], game: [...others.values()] };
});
const most = $derived(isPicture ? 240 : 300);
const groups = $derived(
  [
    {
      name: t("files.ofMap"),
      found: searchPaths(offered?.map ?? [], text, most, kind === "icon" ? buttonsFirst : () => 0),
    },
    { name: t("files.ofGame"), found: searchPaths(offered?.game ?? [], text, most, order) },
  ].filter(({ found }) => found.length > 0),
);
const previewed = $derived.by(() => {
  const path = pointed ?? values[0];
  return path ? modelFile(path, field, fields) : null;
});
/** The path of the model that shows. */
let shown = $state("");

/** The game's music, which is a list of the field's. */
const ofGame = $derived(panel.values.listOf(field)?.entries.map(({ value }) => value) ?? []);

$effect(() => {
  if (!open) return;
  let current = true;
  paths = null;
  problem = "";
  pointed = null;
  const mode = settings.graphicsMode;
  const game = kind === "music" ? ofGame : part("assets").list({ kind, mode });
  Promise.all([part("imports").list(), game]).then(
    ([{ files }, all]) => {
      if (!current) return;
      const map = mapPaths(files, kind, mode);
      const own = new Set(map.map(pathKey));
      paths = { map, game: all.filter((path) => !own.has(pathKey(path))) };
    },
    (error) => {
      if (current) problem = errorText(error);
    },
  );
  return () => {
    current = false;
  };
});

function pick(path: string): void {
  open = false;
  button?.focus();
  onpick([path, ...values.slice(1)].join(","));
}
</script>

{#snippet heading(name: string)}
  {#if paths && paths.map.length > 0}
    <div class="mb-1 text-small tracking-wider text-faint uppercase" aria-hidden="true">{name}</div>
  {/if}
{/snippet}

<IconButton
  name={t("files.pickFor", { field: field.label })}
  title={looks.name}
  icon={looks.icon}
  {open}
  bind:element={button}
  onmousedown={(event) => {
    // The box beside it keeps the cursor until this opens: without it the box gets narrow, and this moves from under the mouse.
    if (!open) event.preventDefault();
  }}
  onclick={() => (open = !open)}
/>

{#if open && button}
  {@const { name } = looks}
  <Popover label={name} anchor={button} large first={() => box} onclose={() => (open = false)}>
    <div class="flex flex-col gap-2 p-1 {kind === 'model' ? 'w-[640px]' : 'w-[430px]'}">
      <input
        class="w-full rounded-ui border border-transparent bg-field px-2 py-1 text-normal outline-none focus:border-accent"
        placeholder={looks.search}
        aria-label={t("files.search")}
        spellcheck="false"
        bind:value={text}
        bind:this={box}
      />
      {#if problem}
        <p class="m-0 text-warning">{problem}</p>
      {:else if !paths}
        <p class="m-0 text-muted">{t("files.reading")}</p>
      {:else if groups.length === 0}
        <p class="m-0 text-muted">{t("files.none", { text })}</p>
      {/if}

      {#if isPicture}
        <div class="flex {listHeight} flex-col gap-2 overflow-auto pr-1" role="listbox" aria-label={name}>
          {#each groups as group (group.name)}
            <div role="group" aria-label={group.name}>
              {@render heading(group.name)}
              <div class="grid grid-cols-9 gap-1">
                {#each group.found as path (path)}
                  <button
                    type="button"
                    role="option"
                    aria-selected={has(path)}
                    aria-label={path}
                    class="grid min-h-[46px] place-items-center rounded-ui border p-0.5 hover:border-accent {has(path)
                      ? 'border-accent bg-accent-background'
                      : 'border-transparent'}"
                    title={path}
                    onclick={() => pick(path)}
                  >
                    <Picture {path} class="size-10" />
                  </button>
                {/each}
              </div>
            </div>
          {/each}
        </div>
      {:else}
        <div class="flex gap-2">
          <div
            class="flex {listHeight} min-w-0 flex-1 flex-col gap-2 overflow-auto pr-1"
            role="listbox"
            aria-label={name}
          >
            {#each groups as group (group.name)}
              <div class="flex flex-col" role="group" aria-label={group.name}>
                {@render heading(group.name)}
                {#each group.found as path (path)}
                  <button
                    type="button"
                    role="option"
                    aria-selected={has(path)}
                    class="shrink-0 truncate rounded-ui px-1.5 py-0.5 text-left font-mono text-mono hover:bg-hover {has(path)
                      ? 'text-accent-text'
                      : 'text-soft'}"
                    title={path}
                    onmouseenter={() => (pointed = path)}
                    onclick={() => pick(path)}
                  >
                    {path}
                  </button>
                {/each}
              </div>
            {/each}
          </div>
          {#if kind === "model"}
            <div class="w-[240px] shrink-0">
              {#if previewed}
                <ModelPreview {...previewed} size={240} bind:shown />
                <p class="m-0 mt-1 truncate font-mono text-mono text-faint" title={shown}>{shown}</p>
              {:else}
                <p
                  class="m-0 flex size-[240px] items-center justify-center rounded-ui border border-dashed border-line text-faint"
                >
                  {t("files.noModel")}
                </p>
              {/if}
            </div>
          {/if}
        </div>
      {/if}
    </div>
  </Popover>
{/if}
