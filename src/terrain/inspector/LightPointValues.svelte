<script lang="ts">
/** The values of the point chosen on a line of the map's light. */
import { lightRules } from "../../bridge/index.ts";
import { TextButton, t } from "../../controls/index.ts";
import {
  ColorValue,
  NumberValue,
  ShownValue,
  TextValue,
  ValueSection,
} from "../../values/index.ts";
import type { ChosenPoint, PointDrag } from "../light/light.svelte.ts";
import {
  clock,
  colorOfHex,
  hexOfColor,
  placeOf,
  qualities,
  readClock,
  type Stand,
  standOf,
  staysAt,
} from "../light/values.ts";
import type { TerrainEditor } from "../terrain.svelte.ts";
import { firstValue } from "./firstValue.ts";
import SkyDisc from "./SkyDisc.svelte";

let { editor, chosen }: { editor: TerrainEditor; chosen: ChosenPoint } = $props();

const { light } = $derived(editor);
const { mark, timeline, value } = $derived(chosen);
const { name, sort } = $derived(qualities[mark.quality]);
/** Whether the value is the same all day, and has no hour. */
const alone = $derived(timeline.points.length === 1);
const stays = $derived(staysAt(timeline.points, mark.point));
const hex = $derived(hexOfColor(value));
const at = $derived(`${mark.quality} ${mark.point}`);

/** The last bearing of a point, and which that was: a lamp that stands straight up has it back once it does not any more. */
let bearing = $state(0);
let bearingOf = $state("");
const stand = $derived(standOf(value, bearingOf === at ? bearing : 0));
$effect(() => {
  bearing = stand.bearing;
  bearingOf = at;
});

function setStand(to: Partial<Stand>): Promise<boolean> | boolean {
  const next = { ...stand, ...to };
  bearing = next.bearing;
  // Straight up it is the same place whatever the bearing.
  return (next.height === 90 && stand.height === 90) || light.set({ value: placeOf(next) });
}

async function setHour(typed: string): Promise<boolean> {
  const hour = readClock(typed);
  return hour !== null && light.set({ hour });
}

/** What the map follows the colour with while it is picked. */
let drag: PointDrag | null = null;

function show(color: string): void {
  if (!drag && color === hex) return;
  drag ??= light.drag();
  drag?.move({ value: colorOfHex(color) });
}

function stopColoring(): void {
  void drag?.end();
  drag = null;
}
</script>

<ValueSection
  title={name}
  note={t(light.kind === "terrain" ? "terrain.light.terrain" : "terrain.light.units")}
  folding={editor.folding}
  key="light"
>
  <div {@attach firstValue(editor)}>
    {#key at}
      {#if stays}
        <ShownValue
          label={t("terrain.hour")}
          value={alone ? t("terrain.light.allDay") : clock(chosen.hour)}
          prose={alone}
        />
      {:else}
        <TextValue label={t("terrain.hour")} value={clock(chosen.hour)} onset={setHour} />
      {/if}
      {#if sort === "color"}
        <!-- It is the colour of this point, and ends with it, or when something else changes the light, such as an undo. -->
        <ColorValue
          label={t("terrain.color")}
          colors={[hex]}
          of={light.others}
          onpicking={show}
          onpick={() => {}}
          onclose={stopColoring}
        />
      {:else if sort === "number"}
        <NumberValue
          label={t("terrain.strength")}
          value={value[0] ?? 0}
          least={0}
          most={lightRules.mostIntensity}
          step={0.05}
          onset={(level) => light.set({ value: [level] })}
        />
      {:else}
        <NumberValue
          label={t("terrain.light.height")}
          value={Math.round(stand.height * 10) / 10}
          least={0}
          most={90}
          step={5}
          onset={(height) => setStand({ height })}
        />
        <NumberValue
          label={t("terrain.light.bearing")}
          value={Math.round(stand.bearing * 10) / 10}
          step={5}
          onset={(bearing) => setStand({ bearing: ((bearing % 360) + 360) % 360 })}
        />
      {/if}
    {/key}
    {#if sort === "direction"}<SkyDisc {light} place={value} />{/if}
  </div>
  {#if !alone}
    <div class="flex flex-wrap gap-1 px-2 py-1.5">
      <TextButton title={t("terrain.light.hold.about")} onclick={light.hold}>{t("terrain.light.hold")}</TextButton>
      <TextButton
        disabled={stays}
        title={stays ? t("terrain.light.firstStays") : undefined}
        onclick={light.remove}>{t("terrain.remove")}</TextButton
      >
    </div>
  {/if}
</ValueSection>
