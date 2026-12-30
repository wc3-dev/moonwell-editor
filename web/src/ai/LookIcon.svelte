<script lang="ts">
/** The icon of a type or a line: the game's, or the page's own where the game has none. */
import { Picture } from "../lists/index.ts";
import type { Look } from "./rows.ts";

let { look }: { look: Look } = $props();
</script>

{#if look.icon}
  <Picture path={look.icon} class="size-4 shrink-0" />
{:else if look.sign}
  {@const Sign = look.sign}
  <span class="shrink-0 text-muted"><Sign size={15} /></span>
{/if}
