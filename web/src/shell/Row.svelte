<script lang="ts">
/** A line of a dialog that says what something is. */
type Props = {
  label: string;
  value: string;
  /** Whether the value is an id, a path or a version. */
  mono?: boolean;
};

let { label, value, mono = false }: Props = $props();
</script>

<div class="flex gap-3 py-0.5">
  <span class="w-32 shrink-0 text-muted">{label}</span>
  <span class="min-w-0 break-words text-normal {mono ? 'font-mono text-mono' : ''}">{value}</span>
</div>
