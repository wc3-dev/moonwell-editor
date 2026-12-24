<script lang="ts">
/** The scripts opened from the trigger editor down the side, and the one that shows at full size (mdlsvensson, 2026-10-31). */
import FileCode from "@lucide/svelte/icons/file-code";
import X from "@lucide/svelte/icons/x";
import { errorText } from "../bridge/index.ts";
import { t } from "../controls/index.ts";
import { currentCodeTheme } from "../settings/index.ts";
import { nameOf, type ScriptEditor } from "./editor.svelte.ts";
import type { CodeEditor } from "./monaco/codeEditor.ts";

let { editor }: { editor: ScriptEditor } = $props();

const { tree, scripts, shown, text } = $derived(editor);
const problem = $derived(editor.problem || tree?.problem);

let failed = $state("");

/** Has Monaco do something, once it has started. */
function withCode(act: (code: CodeEditor) => unknown): void {
  editor
    .code()
    .then(act)
    .catch((error) => (failed = errorText(error)));
}

function attach(element: HTMLElement): () => void {
  let detach: (() => void) | null = null;
  let gone = false;
  withCode((code) => {
    if (!gone) detach = code.attach(element);
  });
  return () => {
    gone = true;
    detach?.();
  };
}

$effect(() => {
  if (!tree || !shown || text === null) return;
  const { language, problem } = tree;
  const script = { id: shown.id, text, language, readOnly: problem !== null };
  withCode((code) => code.show(script));
});
$effect(() => {
  const theme = currentCodeTheme();
  if (!editor.empty) withCode((code) => code.wear(theme));
});
</script>

<main class="grid h-full min-h-0 grid-cols-[260px_1fr] max-[1100px]:grid-cols-[210px_1fr]">
  <aside class="flex min-h-0 flex-col overflow-hidden rounded-ui bg-panel" aria-label={t("scripts.list")}>
    <div class="flex items-center justify-between gap-2 px-2 py-1">
      <span class="text-muted">{t("scripts.list")}</span>
      {#if tree}
        <!-- A map is in one language, which World Editor's settings of it choose. -->
        <span class="rounded-ui border border-line px-1.5 font-mono text-mono text-muted" title={t("scripts.languageHint")}>
          {tree.language === "lua" ? t("scripts.lua") : t("scripts.jass")}
        </span>
      {/if}
    </div>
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
            <FileCode size={15} class="shrink-0 text-muted" />
            <span class="truncate">{name}</span>
          </button>
          <button
            type="button"
            class="shrink-0 rounded-ui p-0.5 text-muted hover:bg-hover hover:text-normal focus:opacity-100 {active
              ? ''
              : 'opacity-0 group-hover:opacity-100'}"
            title={t("scripts.close", { name })}
            aria-label={t("scripts.close", { name })}
            onclick={() => editor.close(script.id)}
          >
            <X size={13} />
          </button>
        </div>
      {/each}
    </div>
  </aside>

  <section
    class="flex min-h-0 min-w-0 flex-col overflow-hidden rounded-ui {editor.empty ? 'bg-panel' : 'bg-[var(--code-bg)]'}"
    aria-label={t("scripts.script")}
  >
    {#if failed || (problem && !editor.empty)}
      <p class="m-0 bg-panel px-3 py-1 text-warning">{failed || problem}</p>
    {/if}
    {#if editor.empty}
      <div class="grid flex-1 place-items-center p-6">
        <p class="m-0 max-w-md text-center text-muted">{t("scripts.empty")}</p>
      </div>
    {:else}
      <div class="min-h-0 flex-1" {@attach attach}></div>
    {/if}
  </section>
</main>
