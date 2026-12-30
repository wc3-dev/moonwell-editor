<script lang="ts">
/** A short mark after a name, such as the graphics that alone have something (`onlyIn`). */
let { text, class: place = "" }: { text: string | undefined; class?: string } = $props();
</script>

{#if text}
  <span class="shrink-0 rounded-ui border border-line px-1 text-[10px] leading-3.5 text-muted {place}">{text}</span>
{/if}
