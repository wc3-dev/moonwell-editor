<script lang="ts">
/** A row with a number that the things chosen have. */

import type { ComponentProps } from "svelte";
import { Row } from "../../controls/index.ts";
import Refused from "./Refused.svelte";
import ValueInput from "./ValueInput.svelte";

let props: ComponentProps<typeof ValueInput> = $props();
</script>

<Row label={props.label}><ValueInput {...props} /></Row>
<Refused values={props.values} of={[props.of]} />
