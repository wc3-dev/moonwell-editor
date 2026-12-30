<script lang="ts">
/** A small button with a text. */
import type { Snippet } from "svelte";
import type { HTMLButtonAttributes } from "svelte/elements";

type Props = { children: Snippet } & Pick<HTMLButtonAttributes, "title" | "disabled" | "onclick">;

let { children, ...rest }: Props = $props();
</script>

<button
  type="button"
  class="inline-flex items-center gap-1 rounded-ui border border-transparent bg-field px-2 py-px text-soft hover:border-muted hover:text-normal disabled:opacity-45 disabled:hover:border-transparent disabled:hover:text-soft"
  {...rest}
>
  {@render children()}
</button>
