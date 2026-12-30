<script lang="ts">
/** The row of a number that the things chosen have. */
import type { ComponentProps } from "svelte";
import { ValueRow } from "../../values/index.ts";
import ThingNumberBox from "./ThingNumberBox.svelte";

type Props = ComponentProps<typeof ThingNumberBox> & Pick<ComponentProps<typeof ValueRow>, "inset">;

let { inset, ...box }: Props = $props();
</script>

<ValueRow label={box.label} {inset} problem={box.values.refusal(box.of)}>
  <ThingNumberBox {...box} />
</ValueRow>
