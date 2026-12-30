<script lang="ts">
/**
 * The icon of a category of functions: World Editor's picture drawn anew, in the theme's colours. One that is not drawn shows as
 * it is in the game.
 */
import { Drawing, drawingOf } from "../controls/index.ts";
import { Picture } from "../lists/index.ts";

type Props = {
  /** The path of World Editor's picture in the game; "" for none. */
  path: string;
  class?: string;
};

let { path, class: size = "size-4" }: Props = $props();

const svg = $derived(drawingOf(path));
</script>

{#if svg}
  <Drawing {svg} class={size} />
{:else}
  <Picture {path} class={size} />
{/if}
