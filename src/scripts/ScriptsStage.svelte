<script lang="ts">
/** The stage of the script editor: the script that shows, at full size (mdlsvensson, 2026-10-31). */
import { errorText } from "../bridge/index.ts";
import { t } from "../controls/index.ts";
import { currentCodeTheme } from "../settings/index.ts";
import type { ScriptEditor } from "./editor.svelte.ts";
import type { CodeEditor } from "./monaco/codeEditor.ts";

let { editor }: { editor: ScriptEditor } = $props();

const { tree, shown, text } = $derived(editor);
const problem = $derived(editor.problem || tree?.problem);

let failed = $state("");

/** Has Monaco do something, once it has started. */
function withCode(act: (code: CodeEditor) => unknown): void {
  editor
    .code()
    .then((code) => {
      failed = "";
      return act(code);
    })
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
