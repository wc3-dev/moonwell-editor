<script lang="ts">
/** The row of a text. */
import type { ComponentProps } from "svelte";
import { TextInput, t } from "../controls/index.ts";
import { typeLook } from "./looks.ts";
import ValueRow from "./ValueRow.svelte";

type Props = Omit<ComponentProps<typeof TextInput>, "look" | "fit"> &
  Pick<ComponentProps<typeof ValueRow>, "inset" | "problem">;

let { inset, problem, placeholder = t("field.empty"), ...box }: Props = $props();
</script>

<ValueRow label={box.label} {inset} {problem}>
  <span class="min-w-0 has-[textarea]:flex-1">
    <TextInput {...box} {placeholder} look={(wrong) => typeLook({ wrong: wrong || !!problem })} fit="text" />
  </span>
</ValueRow>
