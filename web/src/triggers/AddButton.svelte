<script lang="ts">
/** The button at the end of a list's title that adds a function to it. */
import Plus from "@lucide/svelte/icons/plus";
import type { FunctionKind } from "../bridge/index.ts";
import { addsName } from "./menus.ts";

let { kind, onclick }: { kind: FunctionKind; onclick: () => void } = $props();
</script>

<button
  type="button"
  class="ml-auto rounded-[4px] bg-raised p-px text-normal hover:bg-accent hover:text-deep"
  title={addsName(kind)}
  aria-label={addsName(kind)}
  {onclick}
>
  <Plus size={11} />
</button>
