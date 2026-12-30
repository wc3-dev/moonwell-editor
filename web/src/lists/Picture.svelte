<script lang="ts">
/** An icon of the game's by its path. It is not there when the game has no such file. */
import { iconAddress } from "./lists.svelte.ts";

type Props = { path: string; class?: string };

let { path, class: size = "size-5" }: Props = $props();

const source = $derived(iconAddress(path.trim()));
let failed = $state("");
</script>

{#if source && failed !== source}
  <img
    src={source}
    alt=""
    class="block shrink-0 rounded-[2px] {size}"
    loading="lazy"
    draggable="false"
    onerror={() => (failed = source)}
  />
{/if}
