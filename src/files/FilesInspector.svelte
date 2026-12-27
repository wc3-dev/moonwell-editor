<script lang="ts">
/** The inspector of the files' page: where the files chosen are and for whom, and of one what it looks like and what names it. */
import Trash from "@lucide/svelte/icons/trash-2";
import { type ImportedFile, importRules } from "../bridge/index.ts";
import {
  CheckRow,
  IconButton,
  nameWithKey,
  Row,
  Rows,
  Section,
  SelectRow,
  type Shell,
  TextRow,
  t,
  tCount,
} from "../controls/index.ts";
import type { FilesEditor } from "./editor.svelte.ts";
import FilePreview from "./FilePreview.svelte";
import { fileOf, folderOf, kindNames, languageName, modes, sizeOf, sizeText } from "./table.ts";
import UseList from "./UseList.svelte";

let { editor, shell }: { editor: FilesEditor; shell: Pick<Shell, "keyOf"> } = $props();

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

<aside class="flex min-h-0 flex-col overflow-hidden rounded-ui bg-panel" aria-label={t("imports.inspector")}>
  {#if chosen.length > 0}
    <div class="flex shrink-0 items-center gap-2 px-2 py-1">
      <span class="min-w-0 truncate font-semibold text-normal" title={one?.path}>
        {one ? fileOf(one.name) : tCount("imports.several", chosen.length)}
      </span>
      <span class="shrink-0 font-mono text-mono text-faint">{sizeText(sizeOf(chosen))}</span>
      {#if !editor.table.problem}
        <IconButton
          name={t("imports.remove")}
          title={nameWithKey(shell, t("imports.remove"), "deleteObject")}
          icon={Trash}
          class="ml-auto rounded-ui p-[3px]"
          onclick={editor.askRemove}
        />
      {/if}
    </div>
    <!-- The scroll bar has its room always: the model is as wide as the panel. -->
    <div class="min-h-0 flex-1 overflow-auto px-1.5 pb-1.5 [scrollbar-gutter:stable]">
      <div class="flex flex-col gap-2.5" bind:clientWidth={width}>
        {#if !editor.table.problem}
          <Section title={t("imports.place")}>
            <!-- What is typed for a file and refused does not stay for the next one. -->
            {#key editor.table.choices}
              <Rows>
                {#if one}
                  <TextRow
                    label={t("imports.column.name")}
                    value={fileOf(one.name)}
                    onset={(name) => editor.moving.setName(one, name)}
                  />
                {/if}
                <TextRow
                  label={t("imports.column.folder")}
                  value={folder ?? ""}
                  placeholder={folder === undefined ? t("imports.differ") : ""}
                  onset={(folder) => editor.moving.setPlace(chosen, { folder })}
                />
                <SelectRow
                  label={t("imports.column.mode")}
                  options={modes}
                  value={mode ?? null}
                  missing={t("imports.differ")}
                  onpick={(mode) => editor.moving.setPlace(chosen, { mode })}
                />
                <SelectRow
                  label={t("imports.column.locale")}
                  options={locales}
                  value={locale ?? null}
                  missing={t("imports.differ")}
                  onpick={(locale) => editor.moving.setPlace(chosen, { locale })}
                />
                <Row label={t("imports.column.teen")}>
                  <CheckRow
                    name={t("imports.teenOnly")}
                    on={teen ?? null}
                    onchange={(teen) => editor.moving.setPlace(chosen, { teen })}
                  />
                </Row>
                {#if one}
                  <Row label={t("imports.column.kind")}>{kindNames[one.kind]}</Row>
                {/if}
              </Rows>
            {/key}
          </Section>
        {/if}

        <!-- Under the values, which stay where they are from file to file then. -->
        {#if one && width > 0}
          <Section title={t("imports.preview")}><FilePreview file={one} size={width} /></Section>
        {/if}

        {#if one && found}
          {#if found.found?.ofGame}
            <p class="m-0 text-soft">{t("imports.ofGame")}</p>
          {/if}
          <Section title={t("imports.usedBy")} note={found.found ? `${found.found.uses.length}` : ""}>
            {#if found.problem}
              <p class="m-0 text-warning">{found.problem}</p>
            {:else if found.found?.uses.length === 0}
              <p class="m-0 text-faint">{t("imports.unused")}</p>
            {:else if found.found}
              <UseList {editor} uses={found.found.uses} />
            {/if}
          </Section>
        {/if}
      </div>
    </div>
  {:else}
    <p class="mx-2 mt-1.5 text-muted">{t("imports.pick")}</p>
  {/if}
</aside>
