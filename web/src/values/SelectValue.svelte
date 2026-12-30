<script lang="ts" generics="Value extends string | number | null">
/** The row of a value that is one of a list. */
import type { ComponentProps } from "svelte";
import { SelectInput } from "../controls/index.ts";
import { valueLook } from "./looks.ts";
import ValueRow from "./ValueRow.svelte";

type Props = Omit<ComponentProps<typeof SelectInput<Value>>, "class" | "snug"> &
  Pick<ComponentProps<typeof ValueRow>, "inset" | "problem">;

let { inset, problem, ...box }: Props = $props();
</script>

<ValueRow label={box.label} {inset} {problem}>
  <SelectInput {...box} snug class={valueLook({ wrong: !!problem })} />
</ValueRow>
