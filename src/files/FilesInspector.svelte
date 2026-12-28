<script lang="ts">
/**
 * The inspector of the files' page: what is done with the files chosen, where they are and for whom, and of one what it looks like and
 * what names it.
 */
import { type ImportedFile, importRules } from "../bridge/index.ts";
import { IconButton, icons, nameWithKey, type Shell, t, tCount } from "../controls/index.ts";
import {
  Inspector,
  InspectorHead,
  SelectValue,
  ShownValue,
  SwitchValue,
  TextValue,
  ValueSection,
} from "../values/index.ts";
import type { FilesEditor } from "./editor.svelte.ts";
import FilePreview from "./FilePreview.svelte";
import { fileOf, folderOf, kindNames, languageName, modes, sizeOf, sizeText } from "./table.ts";
import UseList from "./UseList.svelte";

let { editor, shell }: { editor: FilesEditor; shell: Pick<Shell, "keyOf"> } = $props();

const { folding } = $derived(editor);
const { chosen } = $derived(editor.table);
const one = $derived(chosen.length === 1 ? chosen[0] : undefined);
const found = $derived(one ? editor.usesOf(one) : null);
const locales = [
  { of: "", name: t("imports.locale.any") },
  ...importRules.locales
    .map((of) => ({ of, name: languageName(of) }))
    .sort((a, b) => a.name.localeCompare(b.name)),
];

/** What all the files chosen have; undefined when they differ. */
function same<Value>(of: (file: ImportedFile) => Value): Value | undefined {
  const [first, ...others] = chosen.map(of);
  return others.every((other) => other === first) ? first : undefined;
}

const folder = $derived(same(({ name }) => folderOf(name)));
const mode = $derived(same((file) => file.mode));
const teen = $derived(same((file) => file.teen));
const locale = $derived(same((file) => file.locale));

let width = $state(0);
</script>

<Inspector label={t("imports.inspector")}>
  {#snippet head()}
    {#if chosen.length > 0}
      <InspectorHead
        title={one ? fileOf(one.name) : tCount("imports.several", chosen.length)}
        hint={one?.path}
        note={sizeText(sizeOf(chosen))}
      >
        <IconButton
          name={t("imports.export")}
          title={nameWithKey(shell, t("imports.export"), "exportFiles")}
          icon={icons.fileOutput}
          onclick={editor.export}
        />
        {#if !editor.table.problem}
          <IconButton
            name={t("imports.remove")}
            title={nameWithKey(shell, t("imports.remove"), "deleteObject")}
            icon={icons.trash}
            onclick={editor.askRemove}
          />
        {/if}
      </InspectorHead>
    {/if}
  {/snippet}
  {#if chosen.length > 0}
    <div class="mx-2" bind:clientWidth={width}></div>
    {#if !editor.table.problem}
      <ValueSection title={t("imports.place")} {folding}>
        <!-- What is typed for a file and refused does not stay for the next one. -->
        {#key editor.table.choices}
          {#if one}
            <TextValue
              label={t("imports.column.name")}
              value={fileOf(one.name)}
              onset={(name) => editor.moving.setName(one, name)}
            />
          {/if}
          <TextValue
            label={t("imports.column.folder")}
            value={folder ?? ""}
            placeholder={folder === undefined ? t("imports.differ") : undefined}
            onset={(folder) => editor.moving.setPlace(chosen, { folder })}
          />
          <SelectValue
            label={t("imports.column.mode")}
            options={modes}
            value={mode ?? null}
            missing={t("imports.differ")}
            onpick={(mode) => editor.moving.setPlace(chosen, { mode })}
          />
          <SelectValue
            label={t("imports.column.locale")}
            options={locales}
            value={locale ?? null}
            missing={t("imports.differ")}
            onpick={(locale) => editor.moving.setPlace(chosen, { locale })}
          />
          <SwitchValue
            label={t("imports.column.teen")}
            hint={t("imports.teenOnly")}
            on={teen ?? null}
            mixed={t("imports.differ")}
            onset={(teen) => editor.moving.setPlace(chosen, { teen })}
          />
          {#if one}<ShownValue label={t("imports.column.kind")} value={kindNames[one.kind]} />{/if}
        {/key}
      </ValueSection>
    {/if}

    <!-- Under the values, which stay where they are from file to file then. -->
    {#if one && width > 0}
      <ValueSection title={t("imports.preview")} {folding} padded>
        <FilePreview file={one} size={width} />
      </ValueSection>
    {/if}

    {#if one && found}
      <ValueSection
        title={t("imports.usedBy")}
        note={found.found ? `${found.found.uses.length}` : ""}
        {folding}
        padded
      >
        {#if found.found?.ofGame}
          <p class="m-0 mb-1.5 text-soft">{t("imports.ofGame")}</p>
        {/if}
        {#if found.problem}
          <p class="m-0 text-warning">{found.problem}</p>
        {:else if found.found?.uses.length === 0}
          <p class="m-0 text-faint">{t("imports.unused")}</p>
        {:else if found.found}
          <UseList {editor} uses={found.found.uses} />
        {/if}
      </ValueSection>
    {/if}
  {:else}
    <p class="mx-2 mt-1.5 text-muted">{t("imports.pick")}</p>
  {/if}
</Inspector>
