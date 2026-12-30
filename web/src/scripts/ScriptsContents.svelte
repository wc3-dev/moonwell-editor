<script lang="ts">
/** The contents of the script editor: the map's own script, and those opened from the trigger editor (mdlsvensson, 2026-10-31). */
import { icons, t } from "../controls/index.ts";
import { nameOf, type ScriptEditor } from "./editor.svelte.ts";

let { editor }: { editor: ScriptEditor } = $props();

const { scripts, shown } = $derived(editor);
</script>

<aside class="flex min-h-0 flex-col overflow-hidden rounded-ui bg-panel" aria-label={t("scripts.list")}>
  <p class="m-0 px-2 py-1 text-muted">{t("scripts.list")}</p>
  <div class="min-h-0 flex-1 overflow-auto py-1">
    {#each scripts as script (script.id)}
      {@const active = script === shown}
      {@const name = nameOf(script)}
      <div
        class="group flex h-[22px] items-center gap-1 pr-1 pl-2 {active
          ? 'bg-selection text-normal [&_*]:text-inherit'
          : 'hover:bg-hover'}"
      >
        <button
          type="button"
          class="flex min-w-0 flex-1 items-center gap-1.5 text-left"
          aria-current={active ? "true" : undefined}
          onclick={() => editor.show(script.id)}
        >
          <icons.fileCode size={15} class="shrink-0 text-muted" />
          <span class="truncate">{name}</span>
        </button>
        {#if script.kind !== "root"}
          <button
            type="button"
            class="shrink-0 rounded-ui p-0.5 text-muted hover:bg-hover hover:text-normal focus:opacity-100 {active
              ? ''
              : 'opacity-0 group-hover:opacity-100'}"
            title={t("scripts.close", { name })}
            aria-label={t("scripts.close", { name })}
            onclick={() => editor.close(script.id)}
          >
            <icons.x size={13} />
          </button>
        {/if}
      </div>
    {/each}
    {#if scripts.length === 1}
      <p class="m-0 px-2 py-1 text-faint">{t("scripts.others")}</p>
    {/if}
  </div>
</aside>
