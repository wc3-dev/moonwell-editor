<script lang="ts">
/** The row of a value that is true or false. A double click anywhere on it turns it, as on its word one click does. */
import type { ComponentProps } from "svelte";
import { doubleClick } from "./doubleClick.ts";
import { valueLook } from "./looks.ts";
import Switch from "./Switch.svelte";
import ValueRow from "./ValueRow.svelte";

type Props = Pick<ComponentProps<typeof Switch>, "label" | "on" | "onset"> &
  Pick<ComponentProps<typeof ValueRow>, "hint" | "inset" | "problem"> & {
    /** What it says when some of what it is for have it on, and others not. */
    mixed?: string;
  };

let { label, on, onset, mixed, hint, inset, problem }: Props = $props();

let word = $state<HTMLButtonElement>();
// In a list that cannot be changed the word is off, and so is its row.
const turning = doubleClick(() => word?.matches(":enabled") && onset(on !== true));
</script>

<ValueRow {label} {hint} {inset} {problem} {...turning}>
  <Switch
    {label}
    {on}
    {onset}
    says={on === null ? mixed : undefined}
    look={valueLook({ wrong: !!problem })}
    bind:element={word}
  />
</ValueRow>
