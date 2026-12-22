<script lang="ts">
/**
 * The Terrain Editor's Regions and Cameras docks: the map's regions or cameras to choose from, and the chosen one's
 * name and values; for cameras, a new one from the view, and the chosen one aimed at the view or looked through.
 * Drawing, moving and resizing are on the map (see MapView).
 */
import { terrainCamera, terrainRegion, terrainSounds, terrainWeathers } from "../api.ts";
import type { CameraLens, CameraMark, RegionLook, WeatherKind } from "../bridge.gen.ts";
import ColorPicker from "../objects/ColorPicker.svelte";
import { type TextKey, t } from "../text.ts";
import Popover from "../ui/Popover.svelte";
import { boxClass, buttonClass, headingClass } from "./dock.ts";
import NumberRow from "./NumberRow.svelte";
import { mapActions, terrainTools } from "./terrainTools.svelte.ts";

type Props = {
  /** Goes up when the map's regions or cameras may have changed. */
  version: number;
};

let { version }: Props = $props();

const kind = $derived(terrainTools.group === "cameras" ? "camera" : "region");
const mark = $derived(terrainTools.mark);
let name = $state("");
let weathers = $state<WeatherKind[]>([]);
let sounds = $state<string[]>([]);
let colouring = $state<HTMLButtonElement | null>(null);

const names = $derived.by(() => {
  void [version, mark];
  const scene = mapActions.now?.scene();
  return ((kind === "region" ? scene?.regions : scene?.cameras) ?? []).map((each, at) => ({
    number: at + 1,
    name: each.name,
  }));
});

$effect(() => {
  name = mark ? (mark.kind === "region" ? mark.region.name : mark.camera.name) : "";
});

$effect(() => {
  if (kind !== "region") return;
  terrainWeathers().then((read) => (weathers = read), console.warn);
  terrainSounds().then((read) => (sounds = read), console.warn);
});

/** Sends the chosen region with some of its values changed. */
function setRegion(to: { name?: string; look?: RegionLook; [edge: string]: unknown }): void {
  if (mark?.kind !== "region") return;
  const { number, region } = mark;
  const { left, bottom, right, top } = region;
  void mapActions.now?.mark("region", () =>
    terrainRegion({ number, left, bottom, right, top, ...to }),
  );
}

/** Sends the chosen camera with some of its values changed. */
function setCamera(to: Partial<CameraMark>, lens?: CameraLens): void {
  if (mark?.kind !== "camera") return;
  const { number, camera } = mark;
  const { x, y, rotation, angleOfAttack, distance } = camera;
  void mapActions.now?.mark("camera", () =>
    terrainCamera({
      number,
      x,
      y,
      rotation,
      angleOfAttack,
      distance,
      ...to,
      ...(lens ? { lens } : {}),
    }),
  );
}

function rename(): void {
  const typed = name.trim();
  if (!mark || !typed) return;
  if (mark.kind === "region" && typed !== mark.region.name) setRegion({ name: typed });
  if (mark.kind === "camera" && typed !== mark.camera.name) setCamera({ name: typed });
}

const edges = [
  { edge: "left", key: "terrain.edge.left" },
  { edge: "bottom", key: "terrain.edge.bottom" },
  { edge: "right", key: "terrain.edge.right" },
  { edge: "top", key: "terrain.edge.top" },
] as const;
const aims = [
  { value: "x", key: "terrain.camera.x" },
  { value: "y", key: "terrain.camera.y" },
  { value: "distance", key: "terrain.camera.distance" },
  { value: "rotation", key: "terrain.camera.rotation" },
  { value: "angleOfAttack", key: "terrain.camera.angleOfAttack" },
] as const;
const lenses: { value: keyof CameraLens; key: TextKey }[] = [
  { value: "z", key: "terrain.camera.z" },
  { value: "roll", key: "terrain.camera.roll" },
  { value: "fieldOfView", key: "terrain.camera.fieldOfView" },
  { value: "nearZ", key: "terrain.camera.nearZ" },
  { value: "farZ", key: "terrain.camera.farZ" },
  { value: "localPitch", key: "terrain.camera.localPitch" },
  { value: "localYaw", key: "terrain.camera.localYaw" },
  { value: "localRoll", key: "terrain.camera.localRoll" },
];
const hex = (color: number) => `#${(color & 0xffffff).toString(16).padStart(6, "0")}`;
</script>

{#if kind === "camera"}
  <section>
    <button type="button" class="{buttonClass} w-full py-1 text-left" onclick={() => mapActions.now?.newCamera()}
      >{t("terrain.cameraFromView")}</button
    >
  </section>
{/if}
{#if mark}
  <section class="rounded-ui bg-raised px-2 py-1.5" aria-label={t("terrain.chosen")}>
    <div class="grid grid-cols-[88px_minmax(0,1fr)] items-center gap-x-2 gap-y-1">
      <label class="text-soft" for="mark-name">{t("terrain.markName")}</label>
      <input
        id="mark-name"
        class={boxClass}
        bind:value={name}
        onblur={rename}
        onkeydown={(event) => {
          if (event.key === "Enter") rename();
        }}
      />
      {#if mark.kind === "region"}
        {@const region = mark.region}
        {#each edges as { edge, key } (edge)}
          <NumberRow label={t(key)} value={region[edge]} step={32} onset={(to) => setRegion({ [edge]: to })} />
        {/each}
        <span class="text-soft">{t("terrain.color")}</span>
        <button
          type="button"
          class="h-5 w-full rounded-ui border border-line hover:border-accent"
          style="background: {hex(region.color)}"
          title={hex(region.color)}
          aria-label={t("terrain.color")}
          onclick={(event) => (colouring = colouring ? null : event.currentTarget)}
        ></button>
        <label class="contents">
          <span class="text-soft">{t("terrain.weather")}</span>
          <select
            class={boxClass}
            value={region.weather}
            onchange={(event) => setRegion({ look: { weather: event.currentTarget.value } })}
          >
            <option value="">{t("terrain.none")}</option>
            {#each weathers as each (each.id)}
              <option value={each.id}>{each.name}</option>
            {/each}
            {#if region.weather && !weathers.some((each) => each.id === region.weather)}
              <option value={region.weather}>{region.weather}</option>
            {/if}
          </select>
        </label>
        <label class="contents">
          <span class="text-soft">{t("terrain.sound")}</span>
          <select
            class={boxClass}
            value={region.sound}
            onchange={(event) => setRegion({ look: { sound: event.currentTarget.value } })}
          >
            <option value="">{t("terrain.none")}</option>
            {#each new Set([...sounds, ...(region.sound ? [region.sound] : [])]) as each (each)}
              <option value={each}>{each}</option>
            {/each}
          </select>
        </label>
      {:else}
        {@const camera = mark.camera}
        {#each aims as { value, key } (value)}
          <NumberRow label={t(key)} value={camera[value]} onset={(to) => setCamera({ [value]: to })} />
        {/each}
        {#each lenses as { value, key } (value)}
          <NumberRow label={t(key)} value={camera[value]} onset={(to) => setCamera({}, { [value]: to })} />
        {/each}
      {/if}
    </div>
    <div class="mt-1.5 flex flex-wrap gap-1">
      {#if mark.kind === "camera"}
        <button type="button" class="{buttonClass} !bg-field" onclick={() => mapActions.now?.aimCamera()}
          >{t("terrain.cameraAim")}</button
        >
        <button type="button" class="{buttonClass} !bg-field" onclick={() => mapActions.now?.lookThrough()}
          >{t("terrain.cameraLook")}</button
        >
      {:else}
        <button type="button" class="{buttonClass} !bg-field" onclick={() => mapActions.now?.frame()}
          >{t("terrain.lookAt")}</button
        >
      {/if}
      <button type="button" class="{buttonClass} !bg-field" onclick={() => mapActions.now?.remove()}
        >{t("mapView.menu.remove")}</button
      >
    </div>
  </section>
{/if}
<section>
  <h3 class={headingClass}>
    <span>{t(kind === "region" ? "header.terrain.regions" : "header.terrain.cameras")}</span>
    <span>{names.length}</span>
  </h3>
  <div class="flex flex-col" role="listbox" aria-label={t(kind === "region" ? "header.terrain.regions" : "header.terrain.cameras")}>
    {#each names as each (each.number)}
      <button
        type="button"
        role="option"
        aria-selected={mark?.number === each.number}
        class="truncate rounded-ui px-1.5 py-0.5 text-left {mark?.number === each.number
          ? 'bg-selection text-normal'
          : 'text-soft hover:bg-hover'}"
        onclick={() => mapActions.now?.chooseMark(kind, each.number)}
        ondblclick={() => (kind === "region" ? mapActions.now?.frame() : mapActions.now?.lookThrough())}>{each.name}</button
      >
    {/each}
  </div>
</section>
{#if colouring && mark?.kind === "region"}
  <Popover anchor={colouring} onclose={() => (colouring = null)}>
    <ColorPicker
      value={hex(mark.region.color)}
      action={t("terrain.setColor")}
      onpick={(css) => {
        colouring = null;
        setRegion({ look: { color: Number.parseInt(css.slice(1), 16) } });
      }}
    />
  </Popover>
{/if}
