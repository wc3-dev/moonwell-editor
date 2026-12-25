<script lang="ts">
/** A row with a player, such as the one something belongs to. */
import type { PlacePlayer } from "../../bridge/index.ts";
import { playerColors, t } from "../../controls/index.ts";
import { playerName } from "../found.ts";
import SelectRow from "./SelectRow.svelte";

type Props = {
  label?: string;
  players: readonly PlacePlayer[];
  /** The player's number; null when the things chosen differ in it. */
  value: number | null;
  onpick: (player: number) => void;
  /** What stands for no player, whose number is -1. Without it there is always one. */
  none?: string;
};

let { label = t("terrain.player"), players, value, onpick, none }: Props = $props();

const options = $derived([
  ...(none === undefined ? [] : [{ of: -1, name: none }]),
  ...players.map(({ number, name }) => ({ of: number, name })),
]);
</script>

<SelectRow
  {label}
  {options}
  {value}
  missing={value === null ? t("terrain.severalPlayers") : playerName(value)}
  {onpick}
>
  {#snippet leading(player)}
    {@const color = playerColors[Number(player)]}
    {#if color}
      <span class="size-2.5 shrink-0 rounded-[2px] border border-line" style:background={color.css}></span>
    {/if}
  {/snippet}
</SelectRow>
