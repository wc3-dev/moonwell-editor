<script lang="ts">
/** The stage of the AI editor: the part of the AI that is picked, as a form or as a list. */
import { Menu, TextButton, t } from "../controls/index.ts";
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

const { ai, entries, entry, here, list, group } = $derived(editor);
const title = $derived(group?.name ?? sectionNames[here.section]);
</script>

{#if entries?.length === 0}
  <div class="flex flex-col items-start gap-2 rounded-ui bg-panel p-4">
    <p class="m-0 text-muted">{t("ai.empty")}</p>
    <div class="flex flex-wrap gap-1">
      {#each races as race (race)}
        <TextButton onclick={() => editor.create(race)}>{t("ai.newOf", { race: raceNames[race] })}</TextButton>
      {/each}
      <TextButton onclick={editor.open}>{t("ai.open")}</TextButton>
    </div>
  </div>
{:else if editor.problem}
  <div class="rounded-ui bg-panel p-4"><p class="m-0 text-warning">{editor.problem}</p></div>
{:else if !ai || !entry}
  <div class="rounded-ui bg-panel p-4"><p class="m-0 text-muted">{t("ai.loading")}</p></div>
{:else}
  <section
    class="flex min-h-0 min-w-0 flex-col overflow-hidden rounded-ui bg-panel"
    aria-label={title}
  >
    {#if ai.entry.problem}
      <div class="flex items-center gap-2 border-b border-line-faint px-3 py-1">
        <p class="m-0 min-w-0 flex-1 text-muted">{ai.entry.problem}</p>
        <TextButton onclick={editor.copy}>{t("ai.copy")}</TextButton>
      </div>
    {/if}
    {#key `${ai.entry.id} ${here.section} ${group?.id ?? ""}`}
      {#if list}
        <LinesTable {editor} {list} {title} />
      {:else}
        <fieldset class="contents" disabled={editor.readOnly}>
          <div class="min-h-0 flex-1 overflow-auto px-3 py-2">
            {#if here.section === "general"}<General {editor} {ai} />{:else}<Heroes {editor} {ai} />{/if}
          </div>
        </fieldset>
      {/if}
    {/key}
  </section>
{/if}

{#if here.menu}
  {#key here.menu}
    <Menu label={t("ai.menu")} {...here.menu} onclose={() => (here.menu = null)} />
  {/key}
{/if}
{#if here.deleting}<DeleteConditions {editor} />{/if}
{#if here.race}<ChangeRace {editor} race={here.race} />{/if}
{#if here.closing}<CloseFile {editor} entry={here.closing} />{/if}
{#if here.adding}<AddToMap {editor} entry={here.adding} />{/if}
{#if here.removing}<RemoveFromMap {editor} {...here.removing} />{/if}
