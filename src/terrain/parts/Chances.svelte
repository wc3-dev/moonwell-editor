<script lang="ts">
/** Types and their chances in percent: a set of drops, or what a thing picked by chance is picked from. */
import Plus from "@lucide/svelte/icons/plus";
import X from "@lucide/svelte/icons/x";
import type { Chance, Kind } from "../../bridge/index.ts";
import { IconButton, NumberInput, TextButton, t } from "../../controls/index.ts";
import type { Listed, ObjectLists } from "../../lists/index.ts";
import { percentLeft, withAt } from "./chances.ts";
import PercentLeft from "./PercentLeft.svelte";
import TypePick from "./TypePick.svelte";

type Props = {
  lists: ObjectLists;
  chances: Chance[];
  kind: Kind;
  /** What there is to pick besides the kind's objects. */
  others?: readonly Listed[];
  onset: (chances: Chance[]) => void;
  /** Takes them with one more, whose type is not picked yet; without it, `onset` does. */
  onadd?: (chances: Chance[]) => void;
};

let { lists, chances, kind, others, onset, onadd = onset }: Props = $props();

// The line the user has just added, which asks for its type at once.
let added = $state(-1);

function add(): void {
  added = chances.length;
  onadd([...chances, { id: "", percent: Math.max(percentLeft(chances), 0) }]);
}
</script>

<div class="flex flex-col gap-1">
  {#each chances as { id, percent }, at (at)}
    <div class="grid grid-cols-[minmax(0,1fr)_64px_20px] items-center gap-1.5">
      <TypePick
        {lists}
        label={t("terrain.type")}
        {kind}
        {others}
        value={id}
        none={t("terrain.nothing")}
        asks={at === added && id === ""}
        onpick={(id) => {
          added = -1;
          onset(withAt(chances, at, { id }));
        }}
      />
      <NumberInput
        label={t("terrain.chance")}
        value={percent}
        least={0}
        most={100}
        whole
        onset={(percent) => onset(withAt(chances, at, { percent }))}
      />
      <IconButton
        name={t("terrain.takeOut")}
        icon={X}
        size={13}
        onclick={() => onset(chances.toSpliced(at, 1))}
      />
    </div>
  {/each}
  <div class="flex items-center">
    <TextButton onclick={add}><Plus size={12} />{t("terrain.addType")}</TextButton>
    <PercentLeft {chances} />
  </div>
</div>
