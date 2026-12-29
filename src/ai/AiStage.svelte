<script lang="ts">
/** The stage of the AI editor: the part of the AI that is picked, as a form or as a list. */
import { dialogOpen, PopMenu, TextButton, t } from "../controls/index.ts";
import { CodeArea } from "../scripts/index.ts";
import AddToMap from "./AddToMap.svelte";
import ChangeRace from "./ChangeRace.svelte";
import CloseFile from "./CloseFile.svelte";
import DeleteConditions from "./DeleteConditions.svelte";
import type { AiEditor } from "./editor.svelte.ts";
import General from "./General.svelte";
import Heroes from "./Heroes.svelte";
import LinesTable from "./LinesTable.svelte";
import RemoveFromMap from "./RemoveFromMap.svelte";
import { raceNames, races, sectionNames } from "./texts.ts";

let { editor }: { editor: AiEditor } = $props();

const { ai, entries, entry, here, list, group, scripts, section, spot } = $derived(editor);
const title = $derived(group?.name ?? sectionNames[section]);

let stage: HTMLElement | undefined = $state();
let hadKeys = false;

const table = () => stage?.querySelector<HTMLElement>('[role="listbox"]');

// Another list than the one that has the keys gets them from it, as when a group is opened with Enter.
$effect.pre(() => {
  void spot;
  hadKeys = table()?.contains(document.activeElement) ?? false;
});
$effect(() => {
  void spot;
  if (hadKeys) table()?.focus({ preventScroll: true });
});

/** Esc works wherever the focus is, unless a box, a menu or a dialog has its own use for it. */
function onescape(event: KeyboardEvent): void {
  if (event.key !== "Escape" || event.defaultPrevented || dialogOpen()) return;
  if (editor.lines.letGo()) event.preventDefault();
}
</script>

<svelte:window onkeydown={onescape} />

{#if scripts.shown !== null}
  <CodeArea
    label={t("ai.script")}
    code={scripts.code}
    of="ai"
    script={scripts.script}
    awaited={scripts.awaited}
    problem={scripts.problem}
    takesFocus={false}
  />
{:else if entries?.length === 0 && scripts.paths}
  <div class="flex flex-col items-start gap-2 rounded-ui bg-panel p-4">
    <p class="m-0 text-muted">{t("ai.empty")}</p>
    <div class="flex flex-wrap gap-1">
      {#each races as race (race)}
        <TextButton onclick={() => editor.files.create(race)}>{t("ai.newOf", { race: raceNames[race] })}</TextButton>
      {/each}
      <TextButton onclick={editor.files.open}>{t("ai.open")}</TextButton>
    </div>
  </div>
{:else if editor.problem || scripts.problem}
  <div class="rounded-ui bg-panel p-4"><p class="m-0 text-warning">{editor.problem || scripts.problem}</p></div>
{:else if !ai || !entry}
  <div class="rounded-ui bg-panel p-4"><p class="m-0 text-muted">{t("ai.loading")}</p></div>
{:else}
  <section
    class="flex min-h-0 min-w-0 flex-col overflow-hidden rounded-ui bg-panel"
    aria-label={title}
    bind:this={stage}
  >
    {#if ai.entry.problem}
      <div class="flex items-center gap-2 border-b border-line-faint px-3 py-1">
        <p class="m-0 min-w-0 flex-1 text-muted">{ai.entry.problem}</p>
        <TextButton onclick={editor.files.copy}>{t("ai.copy")}</TextButton>
      </div>
    {/if}
    {#key spot}
      {#if list}
        <LinesTable {editor} {list} {title} />
      {:else}
        <fieldset class="contents" disabled={editor.readOnly}>
          <div class="min-h-0 flex-1 overflow-auto px-3 py-2">
            {#if section === "general"}<General {editor} {ai} />{:else}<Heroes {editor} {ai} />{/if}
          </div>
        </fieldset>
      {/if}
    {/key}
  </section>
{/if}

<PopMenu label={t("ai.menu")} bind:menu={here.menu} />
{#if here.deleting}<DeleteConditions {editor} />{/if}
{#if here.race}<ChangeRace {editor} race={here.race} />{/if}
{#if here.closing}<CloseFile {editor} entry={here.closing} />{/if}
{#if here.adding}<AddToMap {editor} entry={here.adding} />{/if}
{#if here.removing}<RemoveFromMap {editor} {...here.removing} />{/if}
