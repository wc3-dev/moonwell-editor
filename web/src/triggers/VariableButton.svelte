<script lang="ts">
/** What a variable is, on its card. A click opens its values in a panel under it. */
import { Popover, t } from "../controls/index.ts";
import type { TriggerEditor } from "./editor.svelte.ts";
import VariableValues from "./VariableValues.svelte";

type Props = {
  editor: TriggerEditor;
  id: number;
  text: string;
};

let { editor, id, text }: Props = $props();

const { catalog, here, readOnly, variable } = $derived(editor);
const open = $derived(here.variable === id && variable.now?.id === id);

let button: HTMLButtonElement | undefined = $state();
let panel: HTMLElement | undefined = $state();

function close(): void {
  if (here.variable === id) here.variable = null;
}
</script>

<button
  type="button"
  class="nodrag block w-full px-2 py-1.5 text-left text-normal enabled:hover:bg-hover"
  disabled={readOnly}
  aria-haspopup="dialog"
  aria-expanded={open}
  bind:this={button}
  onclick={() => {
    const next = open ? null : id;
    editor.select(id);
    here.variable = next;
  }}
>
  {text}
</button>
{#if open && button && catalog && variable.now}
  <Popover
    label={t("triggers.inspector")}
    anchor={button}
    large
    first={() => panel?.querySelector("input")}
    has={(target) => target.closest("[data-popup], [role=dialog], [role=alertdialog]") !== null}
    onclose={close}
  >
    <div class="w-[320px] px-2 py-1.5" bind:this={panel}>
      <VariableValues {editor} {catalog} variable={variable.now} />
    </div>
  </Popover>
{/if}
