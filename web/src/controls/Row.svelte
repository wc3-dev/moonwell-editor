<script lang="ts">
/** One of the `Rows`: a name, and what it is the name of. */
import type { Snippet } from "svelte";

let { label, children }: { label: string; children?: Snippet } = $props();
</script>

<span class="truncate text-soft" title={label}>{label}</span>
<div class="min-w-0">{@render children?.()}</div>
