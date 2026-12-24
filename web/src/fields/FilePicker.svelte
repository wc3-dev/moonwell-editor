<script lang="ts">
/**
 * Picks an icon or a model of the game's (mdlsvensson, 2026-10-27): a button that opens a search of them, the icons as a grid
 * and the models as a list beside one of them turning. A field with a list of models gets the one picked in place of its
 * first, and keeps the others. Any other path, such as an import's, is typed in the box.
 */
import Box from "@lucide/svelte/icons/box";
import Image from "@lucide/svelte/icons/image";
import { type AssetKind, errorText, type FieldView, part } from "../bridge/index.ts";
import { IconButton, Popover, t } from "../controls/index.ts";
import { Picture } from "../lists/index.ts";
import { ModelPreview } from "../modelPreview/index.ts";
import { settings } from "../settings/index.ts";
import { byList, modelsFor, searchPaths } from "./files.ts";
import type { FieldPanel } from "./panel.svelte.ts";

type Props = {
  panel: FieldPanel;
  field: FieldView;
  kind: AssetKind;
  onpick: (value: string) => void;
};

let { panel, field, kind, onpick }: Props = $props();

let button = $state<HTMLButtonElement>();
let box = $state<HTMLInputElement>();
let open = $state(false);
let text = $state("");
let paths = $state.raw<string[] | null>(null);
let problem = $state("");
/** The model last under the mouse, which stays in the preview when the mouse leaves the list (mdlsvensson, 2026-10-29). */
let pointed = $state<string | null>(null);

const isIcon = $derived(kind === "icon");
const values = $derived(
  (field.meta === "modelList" ? field.value.split(",") : [field.value]).map((path) => path.trim()),
);
const has = (path: string) => values.some((value) => value.toLowerCase() === path.toLowerCase());
const order = $derived.by(() => {
  if (isIcon) return byList(panel.kindIcons);
  return panel.object ? modelsFor(panel.object.kind, field) : () => 0;
});
const found = $derived(searchPaths(paths ?? [], text, isIcon ? 240 : 300, order));
const previewed = $derived(pointed ?? values[0] ?? "");

$effect(() => {
  if (!open) return;
  let current = true;
  paths = null;
  problem = "";
  pointed = null;
  part("assets")
    .list({ kind, mode: settings.graphicsMode })
    .then(
      (all) => {
        if (current) paths = all;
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
  onpick([path, ...values.slice(1)].join(","));
}
</script>

<IconButton
  name={t("files.pickFor", { field: field.label })}
  title={isIcon ? t("files.pickIcon") : t("files.pickModel")}
  icon={isIcon ? Image : Box}
  {open}
  bind:element={button}
  onclick={() => (open = !open)}
/>

{#if open && button}
  {@const name = isIcon ? t("files.pickIcon") : t("files.pickModel")}
  <Popover label={name} anchor={button} large first={() => box} onclose={() => (open = false)}>
    <div class="flex flex-col gap-2 p-1 {isIcon ? 'w-[430px]' : 'w-[640px]'}">
      <input
        class="w-full rounded-ui border border-transparent bg-field px-2 py-1 text-normal outline-none focus:border-accent"
        placeholder={isIcon ? t("files.searchIcons") : t("files.searchModels")}
        aria-label={t("files.search")}
        spellcheck="false"
        bind:value={text}
        bind:this={box}
      />
      {#if problem}
        <p class="m-0 text-warning">{problem}</p>
      {:else if !paths}
        <p class="m-0 text-muted">{t("files.reading")}</p>
      {:else if found.length === 0}
        <p class="m-0 text-muted">{t("files.none", { text })}</p>
      {/if}

      {#if isIcon}
        <div class="grid max-h-[300px] grid-cols-9 gap-1 overflow-auto pr-1" role="listbox" aria-label={name}>
          {#each found as path (path)}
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
      {:else}
        <div class="flex gap-2">
          <div class="flex max-h-[300px] min-w-0 flex-1 flex-col overflow-auto pr-1" role="listbox" aria-label={name}>
            {#each found as path (path)}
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
          <div class="w-[240px] shrink-0">
            {#if previewed}
              <ModelPreview path={previewed} size={240} />
              <p class="m-0 mt-1 truncate font-mono text-mono text-faint" title={previewed}>{previewed}</p>
            {:else}
              <p
                class="m-0 flex size-[240px] items-center justify-center rounded-ui border border-dashed border-line text-faint"
              >
                {t("files.noModel")}
              </p>
            {/if}
          </div>
        </div>
      {/if}
    </div>
  </Popover>
{/if}
