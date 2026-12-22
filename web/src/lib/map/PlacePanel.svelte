<script lang="ts">
/**
 * The Terrain Editor's Place dock: the kind of thing a click places, chosen with the Object Editor's kind icons and
 * colours, the player a unit or start location goes to, how it is to stand (its facing, and a
 * doodad's size and shape, by chance as World Editor picks them), and the type from the kind's list (the game's and the
 * map's own, as the Object Editor lists them). Drag a placed thing to move it, R turns it, Delete removes it.
 */
import Circle from "@lucide/svelte/icons/circle";
import Flag from "@lucide/svelte/icons/flag";
import Square from "@lucide/svelte/icons/square";
import { iconUrl } from "../api.ts";
import { getEditor } from "../app/editor.svelte.ts";
import type { PlaceKind, PlacePlayer } from "../bridge.gen.ts";
import { kindIcons, kindNames, kindText } from "../objects/tree.ts";
import { type TextKey, t } from "../text.ts";
import ChosenPanel from "./ChosenPanel.svelte";
import { boxClass, headingClass, iconClass } from "./dock.ts";
import NumberRow from "./NumberRow.svelte";
import type { Scaling } from "./placing.ts";
import { chosen, largestBrush, terrainTools } from "./terrainTools.svelte.ts";
import { choiceOf, matching, objectKind, randomThings } from "./types.ts";

type Props = {
  /** The graphics mode the map is drawn in, for the icons. */
  mode: string;
  players: readonly PlacePlayer[];
};

let { mode, players }: Props = $props();

const { objects } = getEditor();

const placeKinds: PlaceKind[] = ["Unit", "Item", "Destructable", "Doodad", "StartLocation"];
const scalings: { scaling: Scaling; key: TextKey }[] = [
  { scaling: "all", key: "terrain.scaling.all" },
  { scaling: "each", key: "terrain.scaling.each" },
  { scaling: "width", key: "terrain.scaling.width" },
  { scaling: "height", key: "terrain.scaling.height" },
  { scaling: "set", key: "terrain.scaling.set" },
];

let filter = $state("");
const place = $derived(terrainTools.place);
const standing = $derived(terrainTools.standing);
const kind = $derived(objectKind[place.kind]);
const isDoodad = $derived(place.kind === "Doodad" || place.kind === "Destructable");
const entries = $derived(
  matching(
    [
      ...(randomThings[place.kind] ?? []),
      ...(kind ? (objects.listed(kind) ?? []).map(choiceOf) : []),
    ],
    filter,
  ),
);
/** Neutral players have no start location. */
const owners = $derived(
  place.kind === "StartLocation" ? players.filter((each) => each.number < 24) : players,
);
const variations = $derived(chosen.type?.samples.length ?? 1);

$effect(() => {
  if (kind) void objects.ensureTree(kind);
});

function choose(next: PlaceKind): void {
  const owner = next === "StartLocation" && place.owner >= 24 ? 0 : place.owner;
  terrainTools.place = { kind: next, type: null, owner };
  terrainTools.standing.variation = null;
}
</script>

<section>
  <div class="flex gap-0.5" role="group" aria-label={t("terrain.placeKind")}>
    {#each placeKinds as each (each)}
      {@const objects = objectKind[each]}
      {@const Icon = objects ? kindIcons[objects] : Flag}
      {@const name = objects ? kindNames[objects] : t("mapView.layer.startLocations")}
      <button
        type="button"
        class="grid h-[26px] w-[30px] place-items-center rounded-ui border {objects ? kindText[objects] : 'text-normal'} {place.kind === each
          ? 'border-accent bg-accent-background'
          : 'border-transparent bg-raised opacity-70 hover:opacity-100'}"
        title={name}
        aria-label={name}
        aria-pressed={place.kind === each}
        onclick={() => choose(each)}
      >
        <Icon size={16} />
      </button>
    {/each}
  </div>
</section>
<ChosenPanel {players} />
<section class="grid grid-cols-[72px_minmax(0,1fr)] items-center gap-x-2 gap-y-1">
  {#if place.kind === "Unit" || place.kind === "StartLocation"}
    <label class="contents">
      <span class="text-soft">{t("terrain.owner")}</span>
      <select id="place-owner" class={boxClass} bind:value={terrainTools.place.owner}>
        {#each owners as player (player.number)}
          <option value={player.number}>{player.name}</option>
        {/each}
      </select>
    </label>
  {/if}
  {#if place.kind !== "StartLocation" && place.kind !== "Item"}
    <NumberRow
      label={t("terrain.facing")}
      value={standing.facing}
      disabled={standing.randomFacing}
      onset={(facing) => (terrainTools.standing.facing = ((facing % 360) + 360) % 360)}
    />
    <span></span>
    <label class="flex cursor-pointer items-center gap-2 text-soft">
      <input type="checkbox" bind:checked={terrainTools.standing.randomFacing} />{t("terrain.randomFacing")}
    </label>
  {/if}
  {#if isDoodad}
    <label class="contents">
      <span class="text-soft">{t("terrain.scale")}</span>
      <select class={boxClass} bind:value={terrainTools.standing.scaling}>
        {#each scalings as { scaling, key } (scaling)}
          <option value={scaling}>{t(key)}</option>
        {/each}
      </select>
    </label>
    {#if standing.scaling !== "all" && standing.scaling !== "each"}
      <NumberRow
        label={t("terrain.scaleSet")}
        value={standing.scale}
        min={0.1}
        max={10}
        step={0.05}
        onset={(scale) => (terrainTools.standing.scale = scale)}
      />
    {/if}
    {#if variations > 1}
      <label class="contents">
        <span class="text-soft">{t("terrain.variation")}</span>
        <select class={boxClass} bind:value={terrainTools.standing.variation}>
          <option value={null}>{t("terrain.random")}</option>
          {#each { length: variations } as _, at (at)}
            <option value={at}>{at + 1}</option>
          {/each}
        </select>
      </label>
    {/if}
    <label class="text-soft" for="place-size">{t("terrain.brush")}</label>
    <div class="flex items-center gap-1.5">
      <input
        id="place-size"
        type="range"
        class="min-w-0 flex-1 accent-[var(--accent-normal)]"
        min="1"
        max={largestBrush}
        bind:value={terrainTools.placeSize}
      />
      <span class="w-4 text-right font-mono text-mono text-normal">{terrainTools.placeSize}</span>
      {#each [{ shape: "Circle", key: "terrain.shape.circle", Icon: Circle }, { shape: "Square", key: "terrain.shape.square", Icon: Square }] as const as { shape, key, Icon } (shape)}
        <button
          type="button"
          class="{iconClass(terrainTools.shape === shape)} !h-[22px] !w-[24px]"
          title={t(key)}
          aria-label={t(key)}
          aria-pressed={terrainTools.shape === shape}
          disabled={terrainTools.placeSize === 1}
          onclick={() => (terrainTools.shape = shape)}><Icon size={12} /></button
        >
      {/each}
    </div>
  {/if}
</section>
{#if kind}
  <section class="flex min-h-0 flex-1 flex-col">
    <h3 class={headingClass}>{t("terrain.placeTypes")}</h3>
    <input
      class={boxClass}
      placeholder={t("terrain.placeFilter")}
      aria-label={t("terrain.placeFilter")}
      bind:value={filter}
    />
    <div class="mt-1.5 flex min-h-0 flex-col" role="listbox" aria-label={t("terrain.placeTypes")}>
      {#each entries as entry (entry.id)}
        <button
          type="button"
          role="option"
          class="flex items-center gap-2 rounded-ui px-1 py-0.5 text-left {place.type === entry.id
            ? 'bg-selection text-normal'
            : 'text-soft hover:bg-hover'}"
          aria-selected={place.type === entry.id}
          onclick={() => {
            terrainTools.place.type = entry.id;
            terrainTools.standing.variation = null;
          }}
        >
          {#if entry.icon}
            <img class="h-5 w-5 shrink-0 rounded-ui" src={iconUrl(entry.icon, mode)} alt="" />
          {/if}
          <span class="min-w-0 flex-1 truncate {kindText[kind]}">{entry.name}</span>
          <span class="font-mono text-mono text-faint">{entry.id}</span>
        </button>
      {/each}
    </div>
  </section>
{/if}
