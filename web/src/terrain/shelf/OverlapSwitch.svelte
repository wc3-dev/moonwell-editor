<script lang="ts">
/** Whether what is moved, placed or pasted may stand in others. */
import { CheckRow, t } from "../../controls/index.ts";
import type { Tools } from "../tools.svelte.ts";

let { tools }: { tools: Tools } = $props();
</script>

<CheckRow
  name={t("terrain.overlap")}
  on={tools.overlap}
  onchange={(on) => (tools.overlap = on)}
/>
