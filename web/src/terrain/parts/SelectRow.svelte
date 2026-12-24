<script lang="ts" generics="Value extends string | number | null">
/** A row with a list to pick one of. */
import type { Snippet } from "svelte";
import { Select } from "../../controls/index.ts";
import Row from "./Row.svelte";

type Props = {
  label: string;
  options: readonly { of: Value; name: string }[];
  value: Value | null;
  onpick: (value: Value) => void;
  /** What it shows for a value that is none of them. */
  missing?: string;
  /** What stands before a name, by its value as text. */
  leading?: Snippet<[string]>;
};

let { label, options, value, onpick, missing = `${value ?? ""}`, leading }: Props = $props();

function pick(picked: string): void {
  const option = options.find(({ of }) => `${of}` === picked);
  if (option) onpick(option.of);
}
</script>

<Row {label}>
  <Select
    {label}
    options={options.map(({ of, name }) => ({ value: `${of}`, label: name }))}
    value={`${value}`}
    {missing}
    onpick={pick}
    {leading}
  />
</Row>
