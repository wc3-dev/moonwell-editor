<script lang="ts">
/** A player's colour with the number in it. */
import { playerColors, t } from "../controls/index.ts";

type Props = {
  /** From 0. */
  number: number;
  class?: string;
};

let { number, class: more = "" }: Props = $props();

const color = $derived(playerColors[number]);
</script>

<span
  class="inline-grid h-4 w-[22px] shrink-0 place-items-center rounded-ui font-mono text-small font-semibold text-white [text-shadow:0_0_2px_#000,0_0_2px_#000] {more}"
  style:background-color={color?.css}
  title={t("playerColor.of", { player: number + 1, color: color?.name ?? "" })}>{number + 1}</span
>
