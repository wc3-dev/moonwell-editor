<script lang="ts">
/** The colours of the players side by side, to pick one of (mdlsvensson, 2026-10-29). */
import { RadioGroup } from "bits-ui";
import { passOn } from "./passOn.ts";
import { playerColors } from "./playerColors.ts";
import { t } from "./text.ts";

type Props = {
  label: string;
  /** Whose is picked, 0 for player 1; null for nobody's, so that each can be picked. */
  player: number | null;
  onpick: (player: number) => void;
};

let { label, player, onpick }: Props = $props();
</script>

<RadioGroup.Root
  class="grid w-[264px] grid-cols-12 gap-0.5"
  orientation="horizontal"
  aria-label={label}
  value={player === null ? "" : String(player)}
  onkeydowncapture={passOn}
  onValueChange={(picked) => onpick(Number(picked))}
>
  {#each playerColors as { id, name, css }, index (id)}
    {@const text = t("playerColor.of", { player: index + 1, color: name })}
    <RadioGroup.Item
      value={String(index)}
      class="aspect-square rounded-ui border {index === player
        ? 'relative z-10 border-deep outline-2 outline-normal'
        : 'border-line hover:border-muted'}"
      style="background-color: {css}"
      title={text}
      aria-label={text}
    />
  {/each}
</RadioGroup.Root>
