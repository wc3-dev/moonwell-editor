<script lang="ts" generics="Value extends string | number | null">
/** A list to pick one of, whose values need not be texts. */
import type { ComponentProps } from "svelte";
import Select from "./Select.svelte";

type Props = {
  options: readonly { of: Value; name: string; badge?: string | undefined }[];
  value: Value | null;
  onpick: (value: Value) => unknown;
} & Pick<
  ComponentProps<typeof Select>,
  "label" | "missing" | "leading" | "snug" | "class" | "disabled"
>;

let { options, value, onpick, missing = `${value ?? ""}`, ...rest }: Props = $props();

function pick(picked: string): unknown {
  const option = options.find(({ of }) => `${of}` === picked);
  return option && onpick(option.of);
}
</script>

<Select
  options={options.map(({ of, name, badge }) => ({ value: `${of}`, label: name, badge }))}
  value={`${value}`}
  {missing}
  onpick={pick}
  {...rest}
/>
