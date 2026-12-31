<script lang="ts">
/** The row of a colour. */
import type { ComponentProps } from "svelte";
import ColorBox from "./ColorBox.svelte";
import ValueRow from "./ValueRow.svelte";

type Props = Omit<ComponentProps<typeof ColorBox>, "class" | "disabled" | "data-field">;

let props: Props = $props();
</script>

<ValueRow label={props.label}>
  <ColorBox {...props} />
</ValueRow>
