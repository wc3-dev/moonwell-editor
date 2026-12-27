<script lang="ts">
/** The box of a new name, in the place of the name in a row of a list. It keeps the clicks in it from the row. */
import { renameBox } from "./renameBox.ts";

type Props = {
  /** The name as it is. */
  value: string;
  /** What the box is called for screen readers. */
  label: string;
  /** Gets the name typed; null when the user gave it up. */
  onname: (name: string | null) => unknown;
  /** What has the focus after a key. */
  next?: Parameters<typeof renameBox>[1];
  class?: string;
};

let { value, label, onname, next, class: look = "" }: Props = $props();
</script>

<input
  class="min-w-0 flex-1 rounded-ui border border-accent bg-field px-1 py-0 text-normal outline-none {look}"
  {value}
  aria-label={label}
  spellcheck="false"
  onclick={(event) => event.stopPropagation()}
  ondblclick={(event) => event.stopPropagation()}
  {@attach renameBox(
    (name) => onname(name),
    () => next?.(),
  )}
/>
