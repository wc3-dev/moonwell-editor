<script lang="ts">
/** A button with a type on it, which opens a search of the objects to pick another. */
import type { Kind } from "../bridge/index.ts";
import { boxLook } from "../controls/index.ts";
import { type Listed, ObjectPicker } from "../lists/index.ts";
import { valueLook } from "../values/index.ts";
import type { AiEditor } from "./editor.svelte.ts";
import LookIcon from "./LookIcon.svelte";
import type { Look } from "./rows.ts";

type Props = {
  editor: AiEditor;
  label: string;
  look: Look;
  kinds: readonly Kind[];
  others?: readonly Listed[];
  first?: readonly Listed[];
  onpick: (picked: Listed) => void;
  /** Whether it is a value in the inspector, and no box of its own. */
  asValue?: boolean;
};

let { editor, label, look, kinds, others, first, onpick, asValue = false }: Props = $props();

let button: HTMLButtonElement | undefined = $state();
let searching = $state(false);
</script>

<button
  type="button"
  class="flex min-w-0 items-center gap-1.5 px-1.5 text-left {asValue
    ? `max-w-full py-px ${valueLook()}`
    : `w-full hover:border-muted ${boxLook()}`}"
  aria-label={label}
  aria-haspopup="dialog"
  aria-expanded={searching}
  disabled={editor.readOnly}
  bind:this={button}
  onclick={() => (searching = !searching)}
>
  <LookIcon {look} />
  <span class="truncate">{look.name}</span>
</button>
{#if searching && button}
  <ObjectPicker
    lists={editor.lists}
    {kinds}
    {others}
    {first}
    anchor={button}
    {onpick}
    onclose={() => (searching = false)}
  />
{/if}
