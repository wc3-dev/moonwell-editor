<script lang="ts">
/** A box with the text that narrows a list. Esc empties it, and does nothing else then. */
import { boxLook } from "./box.ts";

type Props = {
  /** What it is for: it stands in the box while that is empty. */
  label: string;
  /** The box's name for screen readers, where that is not the same. */
  name?: string;
  text: string;
  /** The box itself, to put the cursor in. */
  box?: HTMLInputElement | undefined;
  /** Whether the user asked for it, until it is there and has the cursor. */
  asked?: boolean;
  class?: string;
};

let {
  label,
  name = label,
  text = $bindable(),
  box = $bindable(),
  asked = $bindable(false),
  class: look = "w-full px-2",
}: Props = $props();

$effect(() => {
  if (!asked || !box) return;
  asked = false;
  box.focus();
  box.select();
});

function onkeydown(event: KeyboardEvent): void {
  if (event.key !== "Escape" || !text) return;
  event.preventDefault();
  event.stopPropagation();
  text = "";
}
</script>

<input
  class="{look} {boxLook()}"
  placeholder={label}
  aria-label={name}
  spellcheck="false"
  autocomplete="off"
  bind:this={box}
  bind:value={text}
  {onkeydown}
/>
