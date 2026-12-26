<script lang="ts">
/** The toolbar of the files' page: what brings files in and writes them out, and which of them show. */
import FileInput from "@lucide/svelte/icons/file-input";
import FileOutput from "@lucide/svelte/icons/file-output";
import FolderInput from "@lucide/svelte/icons/folder-input";
import X from "@lucide/svelte/icons/x";
import type { ImportKind, ImportMode } from "../bridge/index.ts";
import {
  boxLook,
  IconButton,
  nameWithKey,
  type Option,
  Select,
  type Shell,
  t,
} from "../controls/index.ts";
import type { FilesEditor } from "./editor.svelte.ts";
import { kindNames, languageName, modes } from "./table.ts";

let { editor, shell }: { editor: FilesEditor; shell: Pick<Shell, "keyOf"> } = $props();

/** The choice that leaves none out. */
const every = "*";

const button =
  "flex h-[22px] shrink-0 items-center gap-1 rounded-ui px-1.5 text-soft hover:bg-hover hover:text-normal disabled:opacity-45 disabled:hover:bg-transparent disabled:hover:text-soft";
const actions = $derived([
  {
    id: "importFiles",
    name: t("imports.importFiles"),
    icon: FileInput,
    off: editor.problem !== "",
    run: editor.importFiles,
  },
  {
    id: "importFolder",
    name: t("imports.importFolder"),
    icon: FolderInput,
    off: editor.problem !== "",
    run: editor.importFolder,
  },
  {
    id: "exportFiles",
    name: t("imports.export"),
    icon: FileOutput,
    off: editor.chosen.length === 0,
    run: editor.export,
  },
]);

/** The choices of a filter: only what the map's files have, and what is chosen. None when that is all the same. */
function choices<Value extends string>(
  all: string,
  has: Iterable<Value>,
  chosen: Value | null,
  name: (value: Value) => string,
): Option[] {
  const values = new Set(has);
  if (chosen !== null) values.add(chosen);
  if (values.size < 2 && chosen === null) return [];
  return [
    { value: every, label: all },
    ...[...values]
      .map((value) => ({ value, label: name(value) }))
      .sort((a, b) => a.label.localeCompare(b.label)),
  ];
}

const files = $derived(editor.files ?? []);
const kinds = $derived(
  choices(
    t("imports.everyKind"),
    files.map(({ kind }) => kind),
    editor.kind,
    (kind) => kindNames[kind],
  ),
);
const shownModes = $derived(
  choices(
    t("imports.everyMode"),
    files.map(({ mode }) => mode),
    editor.mode,
    (mode) => modes.find(({ of }) => of === mode)?.name ?? mode,
  ),
);
const locales = $derived(
  choices(
    t("imports.everyLocale"),
    files.map(({ locale }) => locale),
    editor.locale,
    (locale) => (locale ? languageName(locale) : t("imports.locale.any")),
  ),
);
</script>

<div class="flex shrink-0 gap-0.5" role="group" aria-label={t("imports.actions")}>
  {#each actions as { id, name, icon: Icon, off, run } (id)}
    <button
      type="button"
      class={button}
      title={nameWithKey(shell, name, id)}
      aria-label={name}
      disabled={off}
      onclick={run}
    >
      <Icon size={14} />
      <span class="max-[1040px]:hidden">{name}</span>
    </button>
  {/each}
</div>
<div class="ml-auto flex min-w-0 max-w-[620px] flex-1 items-center gap-1">
  <input
    class="min-w-16 flex-1 px-2 {boxLook()}"
    placeholder={t("imports.filterPlaceholder")}
    aria-label={t("imports.filter")}
    spellcheck="false"
    bind:this={editor.filterBox}
    bind:value={editor.filter}
    onkeydown={(event) => {
      if (event.key !== "Escape" || !editor.filter) return;
      event.stopPropagation();
      editor.filter = "";
    }}
  />
  {#if kinds.length > 0}
    <Select
      label={t("imports.column.kind")}
      options={kinds}
      value={editor.kind ?? every}
      snug
      onpick={(kind) => (editor.kind = kind === every ? null : (kind as ImportKind))}
    />
  {/if}
  {#if shownModes.length > 0}
    <Select
      label={t("imports.column.mode")}
      options={shownModes}
      value={editor.mode ?? every}
      snug
      onpick={(mode) => (editor.mode = mode === every ? null : (mode as ImportMode))}
    />
  {/if}
  {#if locales.length > 0}
    <Select
      label={t("imports.column.locale")}
      options={locales}
      value={editor.locale ?? every}
      snug
      onpick={(locale) => (editor.locale = locale === every ? null : locale)}
    />
  {/if}
  {#if editor.narrowed}
    <IconButton name={t("fields.clearFilters")} icon={X} onclick={editor.clearFilters} />
  {/if}
</div>
