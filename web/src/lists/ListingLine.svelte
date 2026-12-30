<script lang="ts">
/** What a row of a list shows of something: its icon, its name and what stands small after it. */
import type { Snippet } from "svelte";
import type { Listing } from "./PickList.svelte";
import Picture from "./Picture.svelte";

type Props = {
  of: Listing;
  /** What shows its icon, by the path, in place of the picture itself. */
  picture?: Snippet<[path: string]> | undefined;
};

let { of, picture }: Props = $props();

const { name, note, icon } = $derived(of);
</script>

{#if icon}{#if picture}{@render picture(icon)}{:else}<Picture path={icon} class="size-4" />{/if}{/if}
<span class="min-w-0 flex-1 truncate">{name}</span>
{#if note}<span class="font-mono text-mono text-faint">{note}</span>{/if}
