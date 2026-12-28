<script lang="ts">
/** The row of a value that is only shown, all of it. */
import ValueRow from "./ValueRow.svelte";

type Props = {
  label: string;
  value: string;
  /** Whether it is a sentence, and no value as a file has it. */
  prose?: boolean;
};

let { label, value, prose = false }: Props = $props();
</script>

<ValueRow {label}>
  <span class="min-w-0 px-1.5 py-px text-soft wrap-anywhere select-text {prose ? '' : 'font-mono text-mono'}">{value}</span>
</ValueRow>
