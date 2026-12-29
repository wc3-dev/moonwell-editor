<script lang="ts">
/** A script in Monaco (mdlsvensson, 2026-10-31), over a whole stage or in a part of one. */
import { errorText } from "../bridge/index.ts";
import { currentCodeTheme } from "../settings/index.ts";
import type { CodeEditor, Script, ScriptOf } from "./monaco/codeEditor.ts";
import type { SharedCode } from "./sharedCode.ts";

type Props = {
  label: string;
  code: SharedCode;
  /** What the scripts are of that show here. */
  of: ScriptOf;
  /** The one that shows; null until all of it is there. */
  script: Script | null;
  /** What is wrong with it, such as why it cannot be edited; "" for nothing. */
  problem?: string;
  /** Whether it has the caret as it shows. Not where the user goes from one to the next in a list, which keeps the keys. */
  takesFocus?: boolean;
  /** Its height, and what is around it. */
  class?: string;
};

let {
  label,
  code,
  of,
  script,
  problem = "",
  takesFocus = true,
  class: look = "min-h-0",
}: Props = $props();

let failed = $state("");

/** Has Monaco do something, once it has started. */
function withCode(act: (code: CodeEditor) => unknown): void {
  code
    .start()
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
    if (!gone) detach = code.attach(element, of, takesFocus, script?.map ?? null);
  });
  return () => {
    gone = true;
    detach?.();
  };
}

$effect(() => {
  const shown = script;
  if (shown) withCode((code) => code.show(shown));
});
$effect(() => {
  const theme = currentCodeTheme();
  withCode((code) => code.wear(theme));
});
</script>

<section
  class="flex min-w-0 flex-col overflow-hidden rounded-ui bg-[var(--code-bg)] {look}"
  aria-label={label}
>
  {#if failed || problem}
    <p class="m-0 bg-panel px-3 py-1 text-warning">{failed || problem}</p>
  {/if}
  <div class="min-h-0 flex-1" {@attach attach}></div>
</section>
