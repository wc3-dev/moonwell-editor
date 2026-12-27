<script lang="ts">
/** The values of the point chosen on a line of the map's light. */
import { lightRules } from "../../bridge/index.ts";
import {
  ColorPicker,
  NumberRow,
  Popover,
  Row,
  Rows,
  Section,
  TextButton,
  TextRow,
  t,
} from "../../controls/index.ts";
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
const stand = $derived(standOf(value));

const setStand = (to: Partial<Stand>) => light.set({ value: placeOf({ ...stand, ...to }) });

async function setHour(typed: string): Promise<boolean> {
  const hour = readClock(typed);
  return hour !== null && light.set({ hour });
}

/** The button of the colour while its picker is open, and the drag that the map follows it with. */
let coloring = $state.raw<{ button: HTMLElement; from: string; drag: PointDrag | null } | null>(
  null,
);

function stopColoring(): void {
  void coloring?.drag?.end();
  coloring = null;
}

// It is the colour of this point, and ends with it: nothing else says so when the point or the page goes. It ends too when something
// else changes the light, such as an undo.
const at = $derived(`${mark.quality} ${mark.point}`);
$effect(() => {
  void at;
  void light.others;
  return stopColoring;
});

function show(color: string): void {
  if (!coloring) return;
  if (!coloring.drag && color === coloring.from) return;
  coloring.drag ??= light.drag();
  coloring.drag?.move({ value: colorOfHex(color) });
}
</script>

<Section title={name} note={t(light.kind === "terrain" ? "terrain.light.terrain" : "terrain.light.units")}>
  <div {@attach firstValue(editor)}>
    <Rows>
      {#key at}
        {#if stays}
          <Row label={t("terrain.hour")}>
            <span class="text-faint">{alone ? t("terrain.light.allDay") : clock(chosen.hour)}</span>
          </Row>
        {:else}
          <TextRow label={t("terrain.hour")} value={clock(chosen.hour)} onset={setHour} />
        {/if}
        {#if sort === "color"}
          <Row label={t("terrain.color")}>
            <button
              type="button"
              class="block h-[18px] w-full rounded-ui border border-line hover:border-accent"
              style:background={hex}
              title={hex}
              aria-label={t("terrain.color")}
              aria-haspopup="dialog"
              aria-expanded={coloring !== null}
              onclick={({ currentTarget }) => {
                if (coloring) stopColoring();
                else coloring = { button: currentTarget, from: hex, drag: null };
              }}
            ></button>
          </Row>
        {:else if sort === "number"}
          <NumberRow
            label={t("terrain.strength")}
            value={value[0] ?? 0}
            least={0}
            most={lightRules.mostIntensity}
            step={0.05}
            onset={(level) => light.set({ value: [level] })}
          />
        {:else}
          <NumberRow
            label={t("terrain.light.height")}
            value={Math.round(stand.height * 10) / 10}
            least={0}
            most={90}
            step={5}
            onset={(height) => setStand({ height })}
          />
          <NumberRow
            label={t("terrain.light.bearing")}
            value={Math.round(stand.bearing * 10) / 10}
            step={5}
            onset={(bearing) => setStand({ bearing: ((bearing % 360) + 360) % 360 })}
          />
        {/if}
      {/key}
    </Rows>
    {#if sort === "direction"}<SkyDisc {light} place={value} />{/if}
  </div>
  <div class="mt-1.5 flex flex-wrap gap-1">
    {#if !alone}
      <TextButton title={t("terrain.light.hold.about")} onclick={light.hold}>{t("terrain.light.hold")}</TextButton>
      <TextButton
        disabled={stays}
        title={stays ? t("terrain.light.firstStays") : undefined}
        onclick={light.remove}>{t("terrain.remove")}</TextButton
      >
    {/if}
  </div>
</Section>
{#if coloring}
  <Popover label={t("terrain.color")} anchor={coloring.button} onclose={stopColoring}>
    <ColorPicker color={coloring.from} action={t("terrain.setColor")} onpicking={show} onpick={stopColoring} />
  </Popover>
{/if}
