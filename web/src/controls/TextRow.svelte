<script lang="ts">
/** A row with a text to type. */
import type { ComponentProps } from "svelte";
import Row from "./Row.svelte";
import TextInput from "./TextInput.svelte";

let props: ComponentProps<typeof TextInput> = $props();
</script>

<Row label={props.label}><TextInput {...props} /></Row>
