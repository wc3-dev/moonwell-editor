<script lang="ts">
/** The table of all players that a map can have. One that this has not is faint, and comes to it with who plays it. */
import {
  type MapPlayerController,
  type MapPlayerRace,
  type MapPlayerSkin,
  mapPlayerRules,
} from "../bridge/index.ts";
import { SelectInput, TextInput, t } from "../controls/index.ts";
import { Switch, typeLook, valueLook } from "../values/index.ts";
import PlayerMark from "./PlayerMark.svelte";
import type { MapPlayers } from "./players.svelte.ts";

let { players }: { players: MapPlayers } = $props();

const { editable, view } = $derived(players);
const forces = $derived(
  view?.customForces ? view.forces.map(({ name }, of) => ({ of, name })) : null,
);

const controllers: { of: MapPlayerController; name: string }[] = [
  { of: "none", name: t("mapSettings.controller.none") },
  { of: "user", name: t("mapSettings.controller.user") },
  { of: "computer", name: t("mapSettings.controller.computer") },
  { of: "neutral", name: t("mapSettings.controller.neutral") },
  { of: "rescuable", name: t("mapSettings.controller.rescuable") },
];
const races: { of: MapPlayerRace; name: string }[] = [
  { of: "selectable", name: t("mapSettings.race.selectable") },
  { of: "human", name: t("mapSettings.race.human") },
  { of: "orc", name: t("mapSettings.race.orc") },
  { of: "undead", name: t("mapSettings.race.undead") },
  { of: "nightElf", name: t("mapSettings.race.nightElf") },
];
const skins: { of: MapPlayerSkin; name: string }[] = [
  { of: "selected", name: t("mapSettings.skin.selected") },
  { of: "human", name: t("mapSettings.race.human") },
  { of: "orc", name: t("mapSettings.race.orc") },
  { of: "undead", name: t("mapSettings.race.undead") },
  { of: "nightElf", name: t("mapSettings.race.nightElf") },
  { of: "forsaken", name: t("mapSettings.race.forsaken") },
];
</script>

<div class="min-h-0 flex-1 overflow-auto pb-2">
  <table class="border-separate border-spacing-0 text-left" aria-label={t("mapSettings.players")}>
    <thead>
      <tr>
        {#each [t("mapSettings.column.player"), t("mapSettings.column.name"), t("mapSettings.column.controller"), t("mapSettings.column.race"), ...(forces ? [t("mapSettings.column.force")] : []), t("mapSettings.column.fixedStart"), t("mapSettings.column.skin")] as name (name)}
          <th
            class="sticky top-0 z-10 border-b border-line bg-panel px-2 py-1 font-normal whitespace-nowrap text-muted"
            scope="col">{name}</th
          >
        {/each}
      </tr>
    </thead>
    <tbody>
      {#each view?.players ?? [] as player (player.number)}
        {@const { number } = player}
        {@const there = player.controller !== "none"}
        {@const off = !editable || !there}
        {@const of = (what: string) => t("mapSettings.ofPlayer", { what, number: number + 1 })}
        <tr class="group [&>td]:border-b [&>td]:border-line-faint [&>td]:px-0.5 hover:bg-raised">
          <th class="border-b border-line-faint px-2" scope="row">
            <PlayerMark {number} class={there ? "" : "opacity-40"} />
          </th>
          <td class="w-[220px] min-w-[120px]">
            {#if there}
              <TextInput
                label={of(t("mapSettings.column.name"))}
                value={player.name}
                maxlength={mapPlayerRules.nameLength}
                look={(wrong) => typeLook({ wrong })}
                disabled={!editable}
                onset={(name) => players.set(number, { name })}
              />
            {:else}
              <span class="px-1.5 font-mono text-mono text-faint">{player.name}</span>
            {/if}
          </td>
          <td>
            <SelectInput
              label={of(t("mapSettings.column.controller"))}
              options={controllers}
              value={player.controller}
              snug
              disabled={!editable}
              class="{valueLook()} {there ? '' : 'text-faint!'}"
              onpick={(controller) => players.set(number, { controller })}
            />
          </td>
          {#if there}
            <td>
              <SelectInput
                label={of(t("mapSettings.column.race"))}
                options={races}
                value={player.race}
                snug
                disabled={off}
                class={valueLook()}
                onpick={(race) => players.set(number, { race })}
              />
            </td>
            {#if forces}
              <td>
                <SelectInput
                  label={of(t("mapSettings.column.force"))}
                  options={forces}
                  value={players.forceOf(number)}
                  missing={t("value.none")}
                  snug
                  disabled={off}
                  class={valueLook()}
                  onpick={(force) => players.move([number], force)}
                />
              </td>
            {/if}
            <td>
              <fieldset class="contents" disabled={off}>
                <Switch
                  label={of(t("mapSettings.column.fixedStart"))}
                  on={player.fixedStart}
                  look={valueLook()}
                  onset={(fixedStart) => players.set(number, { fixedStart })}
                />
              </fieldset>
            </td>
            <td>
              <!-- World Editor has it for the users alone. -->
              {#if player.controller === "user"}
                <SelectInput
                  label={of(t("mapSettings.column.skin"))}
                  options={skins}
                  value={player.skin}
                  snug
                  disabled={off}
                  class={valueLook()}
                  onpick={(skin) => players.set(number, { skin })}
                />
              {/if}
            </td>
          {:else}
            <td colspan={forces ? 4 : 3}></td>
          {/if}
        </tr>
      {/each}
    </tbody>
  </table>
</div>
