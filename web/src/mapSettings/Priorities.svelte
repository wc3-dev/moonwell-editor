<script lang="ts">
/** Near which allies, and far from which enemies, each player is to start: a table of the players by the players for each. */
import type { MapPriority } from "../bridge/index.ts";
import { icons, t } from "../controls/index.ts";
import { type Folding, ValueSection } from "../values/index.ts";
import PlayerMark from "./PlayerMark.svelte";
import type { MapPlayers } from "./players.svelte.ts";

let { players, folding }: { players: MapPlayers; folding: Folding } = $props();

const { editable, users } = $derived(players);

const names: Record<MapPriority, string> = {
  none: t("value.none"),
  low: t("mapSettings.priority.low"),
  high: t("mapSettings.priority.high"),
};
const next: Record<MapPriority, MapPriority> = { none: "low", low: "high", high: "none" };
const looks: Record<MapPriority, string> = {
  none: "text-faint",
  low: "bg-raised text-normal",
  high: "bg-accent-background text-accent-text",
};
const tables = [
  { enemies: false, name: t("mapSettings.allyPriorities") },
  { enemies: true, name: t("mapSettings.enemyPriorities") },
];
</script>

<div class="min-h-0 flex-1 overflow-auto pb-2">
  {#if users.length < 2}
    <p class="mx-2 mt-1.5 text-muted">{t("mapSettings.fewUsers")}</p>
  {:else}
    {#each tables as { enemies, name } (name)}
      <ValueSection title={name} {folding}>
        <div class="overflow-x-auto">
          <table class="border-separate border-spacing-0.5 px-2 py-1" aria-label={name}>
            <thead>
              <tr>
                <td></td>
                {#each users as { number } (number)}
                  <th scope="col"><PlayerMark {number} /></th>
                {/each}
              </tr>
            </thead>
            <tbody>
              {#each users as { number, name: player } (number)}
                <tr>
                  <th class="pr-2 text-left font-normal whitespace-nowrap" scope="row">
                    <span class="flex items-center gap-1.5">
                      <PlayerMark {number} />
                      <span class="max-w-[160px] truncate">{player}</span>
                    </span>
                  </th>
                  {#each users as other (other.number)}
                    <td class="p-0">
                      {#if other.number !== number}
                        {@const priority = players.priorityOf(enemies, number, other.number)}
                        {@const says = t(
                          enemies ? "mapSettings.priority.farFrom" : "mapSettings.priority.near",
                          { player, other: other.name, priority: names[priority] },
                        )}
                        <button
                          type="button"
                          class="grid h-5 w-10 place-items-center rounded-ui border border-line-faint text-small enabled:hover:border-accent disabled:opacity-45 {looks[
                            priority
                          ]}"
                          disabled={!editable}
                          title={says}
                          aria-label={says}
                          onclick={() =>
                            void players.setPriorities(enemies, [
                              { player: number, other: other.number, priority: next[priority] },
                            ])}
                        >
                          {#if priority === "none"}<icons.minus size={9} />{:else}{names[priority]}{/if}
                        </button>
                      {/if}
                    </td>
                  {/each}
                </tr>
              {/each}
            </tbody>
          </table>
        </div>
      </ValueSection>
    {/each}
  {/if}
</div>
