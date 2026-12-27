<script lang="ts">
/** The toolbar of the files' page: what brings files in and writes them out, and which of them show. */
import FileInput from "@lucide/svelte/icons/file-input";
import FileOutput from "@lucide/svelte/icons/file-output";
import FolderInput from "@lucide/svelte/icons/folder-input";
import X from "@lucide/svelte/icons/x";
import type { ImportKind, ImportMode } from "../bridge/index.ts";
import {
  FilterBox,
  IconButton,
  nameWithKey,
  type Option,
  Select,
  type Shell,
  t,
} from "../controls/index.ts";
import type { FilesEditor } from "./editor.svelte.ts";
import { kindNames, languageName, modeNames } from "./table.ts";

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
    off: editor.table.problem !== "",
    run: editor.importing.files,
  },
  {
    id: "importFolder",
    name: t("imports.importFolder"),
    icon: FolderInput,
    off: editor.table.problem !== "",
    run: editor.importing.folder,
  },
  {
    id: "exportFiles",
    name: t("imports.export"),
    icon: FileOutput,
    off: editor.table.chosen.length === 0,
    run: editor.export,
  },
]);

/**
 * The choices of a filter: only what the map's files have, and what is chosen. None when that is all the same. `none` is what a file
 * has that is for all: it comes before the others, under a name that tells it from the choice of every file.
 */
function choices<Value extends string>(
  all: string,
  has: Iterable<Value>,
  chosen: Value | null,
  name: (value: Value) => string,
  none?: Option,
): Option[] {
  const values = new Set(has);
  if (chosen !== null) values.add(chosen);
  if (values.size < 2 && chosen === null) return [];
  const others = [...values].filter((value) => value !== none?.value);
  return [
    { value: every, label: all },
    ...(none && others.length < values.size ? [none] : []),
    ...others
      .map((value) => ({ value, label: name(value) }))
      .sort((a, b) => a.label.localeCompare(b.label)),
  ];
}

const files = $derived(editor.table.files ?? []);
const kinds = $derived(
  choices(
    t("imports.everyKind"),
    files.map(({ kind }) => kind),
    editor.table.kind,
    (kind) => kindNames[kind],
  ),
);
const shownModes = $derived(
  choices(
    t("imports.everyMode"),
    files.map(({ mode }) => mode),
    editor.table.mode,
    (mode) => modeNames[mode],
    { value: "any", label: t("imports.mode.none") },
  ),
);
const locales = $derived(
  choices(
    t("imports.everyLocale"),
    files.map(({ locale }) => locale),
    editor.table.locale,
    languageName,
    { value: "", label: t("imports.locale.none") },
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
      <span class="hidden @[480px]:inline">{name}</span>
    </button>
  {/each}
</div>
<div class="ml-auto flex min-w-0 max-w-[620px] flex-1 items-center gap-1">
  <FilterBox
    class="min-w-16 flex-1 px-2"
    label={t("imports.filterPlaceholder")}
    name={t("imports.filter")}
    bind:box={editor.table.filterBox}
    bind:text={editor.table.filter}
  />
  {#if kinds.length > 0}
    <Select
      label={t("imports.column.kind")}
      options={kinds}
      value={editor.table.kind ?? every}
      snug
      onpick={(kind) => (editor.table.kind = kind === every ? null : (kind as ImportKind))}
    />
  {/if}
  {#if shownModes.length > 0}
    <Select
      label={t("imports.column.mode")}
      options={shownModes}
      value={editor.table.mode ?? every}
      snug
      onpick={(mode) => (editor.table.mode = mode === every ? null : (mode as ImportMode))}
    />
  {/if}
  {#if locales.length > 0}
    <Select
      label={t("imports.column.locale")}
      options={locales}
      value={editor.table.locale ?? every}
      snug
      onpick={(locale) => (editor.table.locale = locale === every ? null : locale)}
    />
  {/if}
  {#if editor.table.narrowed}
    <IconButton name={t("fields.clearFilters")} icon={X} onclick={editor.table.clearFilters} />
  {/if}
</div>
