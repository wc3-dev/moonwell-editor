<script lang="ts">
/** The sets of items a thing or a table drops: the game drops one item of each. */
import Plus from "@lucide/svelte/icons/plus";
import type { DropSet } from "../../bridge.gen.ts";
import { t } from "../../text.ts";
import { buttonClass } from "../dock.ts";
import { randomItems } from "../types.ts";
import ChanceList from "./ChanceList.svelte";

type Props = { sets: DropSet[]; onset: (sets: DropSet[]) => void };

let { sets, onset }: Props = $props();
</script>

<div class="flex flex-col gap-1.5">
  {#each sets as set, at (at)}
    <section class="rounded-ui border border-line-faint p-1.5" aria-label={t("terrain.dropSet", { number: at + 1 })}>
      <h4 class="m-0 mb-1 flex justify-between text-small text-faint">
        <span>{t("terrain.dropSet", { number: at + 1 })}</span>
        <button
          type="button"
          class="text-faint hover:text-warning"
          onclick={() => onset(sets.filter((_, index) => index !== at))}>{t("terrain.removeSet")}</button
        >
      </h4>
      <ChanceList
        chances={set.items}
        kinds={["item"]}
        others={randomItems}
        onset={(items) => onset(sets.map((each, index) => (index === at ? { items } : each)))}
      />
    </section>
  {/each}
  <button
    type="button"
    class="{buttonClass} flex items-center gap-1 self-start"
    onclick={() => onset([...sets, { items: [{ id: "", percent: 100 }] }])}
    ><Plus size={12} />{t("terrain.addSet")}</button
  >
</div>
