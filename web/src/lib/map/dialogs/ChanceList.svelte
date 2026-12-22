<script lang="ts">
/** Types and their chances in percent, with what is left over for nothing: a set of drops, or a random thing's list. */
import Plus from "@lucide/svelte/icons/plus";
import X from "@lucide/svelte/icons/x";
import type { Kind } from "../../api.ts";
import type { Chance } from "../../bridge.gen.ts";
import { t } from "../../text.ts";
import { boxClass, buttonClass } from "../dock.ts";
import TypePick from "../TypePick.svelte";
import type { TypeChoice } from "../types.ts";

type Props = {
  chances: Chance[];
  kinds: readonly Kind[];
  others?: readonly TypeChoice[];
  onset: (chances: Chance[]) => void;
};

let { chances, kinds, others = [], onset }: Props = $props();

const left = $derived(100 - chances.reduce((sum, each) => sum + each.percent, 0));

function change(at: number, to: Partial<Chance>): void {
  onset(chances.map((each, index) => (index === at ? { ...each, ...to } : each)));
}
</script>

<div class="flex flex-col gap-1">
  {#each chances as chance, at (at)}
    <div class="grid grid-cols-[minmax(0,1fr)_64px_20px] items-center gap-1.5">
      <TypePick
        {kinds}
        {others}
        value={chance.id}
        label={t("terrain.type")}
        none={t("terrain.nothing")}
        onpick={(id) => change(at, { id })}
      />
      <input
        type="number"
        class="{boxClass} font-mono text-mono"
        min="0"
        max="100"
        aria-label={t("terrain.chance")}
        value={chance.percent}
        onchange={(event) =>
          change(at, { percent: Math.min(Math.max(Math.round(event.currentTarget.valueAsNumber) || 0, 0), 100) })}
      />
      <button
        type="button"
        class="text-faint hover:text-warning"
        aria-label={t("terrain.takeOut")}
        title={t("terrain.takeOut")}
        onclick={() => onset(chances.filter((_, index) => index !== at))}><X size={13} /></button
      >
    </div>
  {/each}
  <div class="flex items-center justify-between">
    <button
      type="button"
      class="{buttonClass} flex items-center gap-1"
      onclick={() => onset([...chances, { id: "", percent: Math.max(left, 0) }])}
      ><Plus size={12} />{t("terrain.addType")}</button
    >
    <span class="text-small {left < 0 ? 'text-warning' : 'text-faint'}"
      >{left < 0 ? t("terrain.chanceOver", { over: -left }) : t("terrain.chanceLeft", { left })}</span
    >
  </div>
</div>
