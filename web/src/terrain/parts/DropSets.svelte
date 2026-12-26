<script lang="ts">
/** The sets of items that something drops: the game drops one item of each. */
import Plus from "@lucide/svelte/icons/plus";
import type { DropSet } from "../../bridge/index.ts";
import { TextButton, t } from "../../controls/index.ts";
import type { ObjectLists } from "../../lists/index.ts";
import { randomItems } from "../types.ts";
import Chances from "./Chances.svelte";

type Props = {
  lists: ObjectLists;
  sets: DropSet[];
  /** Takes them with one more item or set, whose type is not picked yet; without it, `onset` does. */
  onadd?: (sets: DropSet[]) => void;
  onset: (sets: DropSet[]) => void;
};

let { lists, sets, onset, onadd = onset }: Props = $props();
</script>

<div class="flex flex-col items-start gap-1.5">
  {#each sets as { items }, at (at)}
    {@const name = t("terrain.drops.set", { number: at + 1 })}
    <section class="w-full rounded-ui border border-line-faint p-1.5" aria-label={name}>
      <div class="mb-1 flex items-center justify-between text-small text-faint">
        {name}
        <TextButton onclick={() => onset(sets.toSpliced(at, 1))}>{t("terrain.drops.remove")}</TextButton>
      </div>
      <Chances
        {lists}
        chances={items}
        kind="item"
        others={randomItems}
        onadd={(items) => onadd(sets.with(at, { items }))}
        onset={(items) => onset(sets.with(at, { items }))}
      />
    </section>
  {/each}
  <TextButton onclick={() => onadd([...sets, { items: [{ id: "", percent: 100 }] }])}>
    <Plus size={12} />{t("terrain.drops.add")}
  </TextButton>
</div>
