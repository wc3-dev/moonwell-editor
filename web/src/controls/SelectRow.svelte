<script lang="ts" generics="Value extends string | number | null">
/** A row with a list to pick one of. */
import type { ComponentProps } from "svelte";
import Row from "./Row.svelte";
import SelectInput from "./SelectInput.svelte";

let props: ComponentProps<typeof SelectInput<Value>> = $props();
</script>

<Row label={props.label}><SelectInput {...props} /></Row>
