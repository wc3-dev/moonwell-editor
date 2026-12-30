<script lang="ts">
/**
 * What a subject shows in the window. It keeps its props until it is gone. Read from the shell, they would be new ones after
 * each edit of the map, which starts its effects again, and those of the next page once that is chosen, while this one still
 * has something to send or to close.
 */
import { untrack } from "svelte";
import type { View } from "../controls/index.ts";

let { view }: { view: View } = $props();

const { component: Shown, props: own } = untrack(() => view);
</script>

<Shown {...own} />
