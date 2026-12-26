<script lang="ts">
/** A row with a number to type. */
import type { ComponentProps } from "svelte";
import NumberInput from "./NumberInput.svelte";
import Row from "./Row.svelte";

let props: ComponentProps<typeof NumberInput> = $props();
</script>

<Row label={props.label}><NumberInput {...props} /></Row>
