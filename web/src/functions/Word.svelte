<script lang="ts">
/** A parameter in a sentence: a button that opens it. */
import type { ParameterView } from "../bridge/index.ts";

type Props = {
  parameter: ParameterView;
  name?: string;
  /** The path of the parameter that is open; "" for none. */
  open: string;
  onopen: (path: string) => void;
};

let { parameter, name = parameter.name, open, onopen }: Props = $props();
</script>

<button
  type="button"
  class="rounded-ui px-0.5 text-left {parameter.path === open
    ? 'bg-accent-background text-normal'
    : `underline decoration-dotted underline-offset-2 hover:bg-hover ${parameter.kind === 'none' ? 'text-warning' : 'text-accent-text'}`}"
  title={name}
  data-word={parameter.path}
  aria-current={parameter.path === open ? "true" : undefined}
  onclick={() => onopen(parameter.path)}>{parameter.text}</button
>
