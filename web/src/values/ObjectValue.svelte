<script lang="ts">
/** The row of a value that is an object, or none. */
import type { ComponentProps, Snippet } from "svelte";
import type { Kind } from "../bridge/index.ts";
import ObjectsBox from "./ObjectsBox.svelte";
import ValueRow from "./ValueRow.svelte";

type Props = Pick<ComponentProps<typeof ObjectsBox>, "lists" | "onopen" | "keeps" | "asks"> &
  Pick<ComponentProps<typeof ValueRow>, "inset" | "problem"> & {
    label: string;
    kind: Kind;
    /** Its id; "" for none. */
    value: string;
    onpick: (id: string) => unknown;
    /** What stands after it. */
    children?: Snippet;
  };

let { label, kind, value, onpick, children, inset, problem, ...box }: Props = $props();
</script>

<ValueRow {label} {inset} {problem}>
  <ObjectsBox
    {...box}
    {label}
    kinds={[kind]}
    ids={value ? [value] : []}
    one
    wrong={!!problem}
    onset={([id = ""]) => onpick(id)}
  />
  {@render children?.()}
</ValueRow>
