<script lang="ts">
/** Who is in which force, and what the players of each share. A map without forces of its own has everybody in one. */
import { type MapForceShare, mapPlayerRules } from "../bridge/index.ts";
import { IconButton, icons, playerColors, t } from "../controls/index.ts";
import { Folding, SwitchValue, TextValue, ValueRow, ValueSection } from "../values/index.ts";
import PlayerMark from "./PlayerMark.svelte";
import type { MapPlayers } from "./players.svelte.ts";

let { players, folding }: { players: MapPlayers; folding: Folding } = $props();

const { editable, there, view } = $derived(players);

const shares: { of: MapForceShare; name: string; inset?: boolean }[] = [
  { of: "allied", name: t("mapSettings.share.allied") },
  { of: "alliedVictory", name: t("mapSettings.share.alliedVictory") },
  { of: "vision", name: t("mapSettings.share.vision") },
  { of: "control", name: t("mapSettings.share.control"), inset: true },
  { of: "advancedControl", name: t("mapSettings.share.advancedControl"), inset: true },
];
</script>

<div class="min-h-0 flex-1 overflow-auto pb-2 [--names:210px]">
  <fieldset class="contents" disabled={!editable}>
    <div class="border-t border-line-faint">
      <SwitchValue
        label={t("mapSettings.customForces")}
        on={view?.customForces ?? false}
        onset={(custom) => players.useForces({ custom })}
      />
      {#if view?.customForces}
        <SwitchValue
          label={t("mapSettings.fixedPlayers")}
          on={view.fixed}
          onset={(fixed) => players.useForces({ fixed })}
        />
      {/if}
    </div>
    {#if view?.customForces}
      {#each view.forces as force, at (at)}
        <ValueSection title={force.name} key={`force ${at}`} {folding}>
          {#snippet action()}
            {#if view.forces.length > 1}
              <IconButton
                name={t("mapSettings.removeForce", { name: force.name })}
                title={t("mapSettings.removeForceShort")}
                icon={icons.trash}
                size={12}
                class="px-1.5"
                once
                onclick={() => void players.removeForce(at)}
              />
            {/if}
          {/snippet}
          <TextValue
            label={t("mapSettings.column.name")}
            value={force.name}
            maxlength={mapPlayerRules.nameLength}
            onset={(name) => players.renameForce(at, name)}
          />
          <ValueRow label={t("mapSettings.players")}>
            <span class="flex flex-wrap gap-1 px-1 py-1">
              {#each there as { number, name } (number)}
                {@const own = force.players.includes(number)}
                <button
                  type="button"
                  class="flex items-center gap-1 rounded-ui border px-1 py-px disabled:opacity-45 {own
                    ? 'border-line bg-raised text-normal'
                    : 'border-dashed border-line text-faint opacity-60 enabled:hover:border-accent enabled:hover:opacity-100'}"
                  aria-pressed={own}
                  title={own
                    ? t("playerColor.of", { player: number + 1, color: playerColors[number]?.name ?? "" })
                    : t("mapSettings.moveHere", { player: name, force: force.name })}
                  onclick={() => own || void players.move([number], at)}
                >
                  <PlayerMark {number} />
                  <span class="max-w-[140px] truncate">{name}</span>
                </button>
              {/each}
            </span>
          </ValueRow>
          {#each shares as { of, name, inset } (of)}
            <SwitchValue
              label={name}
              {inset}
              on={force.shares.includes(of)}
              onset={(on) => players.share(at, of, on)}
            />
          {/each}
        </ValueSection>
      {/each}
    {/if}
  </fieldset>
</div>
