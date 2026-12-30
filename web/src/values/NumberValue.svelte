<script lang="ts">
/** The row of a number. */
import type { ComponentProps } from "svelte";
import { NumberInput } from "../controls/index.ts";
import { typeLook } from "./looks.ts";
import ValueRow from "./ValueRow.svelte";

type Props = Omit<ComponentProps<typeof NumberInput>, "look" | "snug"> &
  Pick<ComponentProps<typeof ValueRow>, "inset" | "problem">;

let { inset, problem, ...box }: Props = $props();
</script>

<ValueRow label={box.label} {inset} {problem}>
  <NumberInput {...box} look={(wrong) => typeLook({ wrong: wrong || !!problem })} snug />
</ValueRow>
