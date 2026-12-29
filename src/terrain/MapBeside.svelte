<script lang="ts">
/**
 * The map beside another page's work (`Shell.mapBeside`): it shows what that is about, and a click gives the page what is under the
 * mouse. The camera is moved as on the map's own page, which has it back as it was.
 */
import { onDestroy, untrack } from "svelte";
import type { MapBeside, MapSpot, Pointed } from "../controls/index.ts";
import { t } from "../controls/index.ts";
import type { At, Mark, Outline } from "../mapView/index.ts";
import { allLayers } from "../mapView/index.ts";
import { around } from "./change.ts";
import { describe, type Found, foundAt } from "./found.ts";
import { circle } from "./groundTools.ts";
import { isDragged } from "./hands/hand.ts";
import { ghostOf, spotAt } from "./placing.ts";
import type { TerrainEditor } from "./terrain.svelte.ts";

type Props = { editor: TerrainEditor; beside: MapBeside };

let { editor, beside }: Props = $props();

/** More rings than this only slow the map down. */
const mostRings = 300;
const mostGhosts = 12;
const none: ReadonlySet<number> = new Set();

const { drawn, offers, view } = untrack(() => editor);
untrack(() => editor).followMap();

const goBack = view.remember();
const { returns } = untrack(() => editor);
onDestroy(() => {
  cancelAnimationFrame(frame);
  beside.over(null);
  // The user may have gone back to a place of the map's own page, where the view is that place's already.
  if (editor.returns === returns) goBack();
});

let found = $state.raw<Found | null>(null);
let pressed: At | null = null;
let frame = 0;

const pointed = $derived(found && pointedOf(found));
const says = $derived.by(() => {
  if (!pointed) return "";
  const said = beside.saysOf(pointed);
  const more = pointed.what === "region" && beside.takes.includes("point");
  return more ? t("terrain.beside.shift", { said }) : said;
});

/** The things the script has a name for, by that. */
const things = $derived(
  new Map(
    [...drawn.roster.values()].flatMap((thing) =>
      thing.ref ? [[thing.ref, thing.number] as const] : [],
    ),
  ),
);

$effect(() => {
  // What another page is about shows, though the map's own page may hide it.
  const { takes } = beside;
  view.hide(none);
  view.layers = {
    ...editor.layers,
    gridColor: editor.sight.gridColor,
    kinds: allLayers.kinds,
    regions: true,
    cameras: takes.includes("camera") || beside.names.some(isCamera),
  };
});

const named = $derived(beside.names.flatMap((name) => things.get(name) ?? []));
$effect(() => {
  const { asks, takes } = beside;
  const fits = asks
    ? [...drawn.roster.values()].filter(
        ({ kind }) => takes.some((what) => what === kind) && (kind === "unit" || kind === "item"),
      )
    : [];
  if (fits.length > 0 && fits.length <= mostRings) {
    view.choose(
      fits.map(({ number }) => number),
      true,
    );
  } else view.choose(named);
});

$effect(() => {
  const under = found?.what === "mark" ? [found.mark] : [];
  view.mark([...beside.names.flatMap(markOf), ...under]);
});

$effect(() => {
  // A map that is drawn later has none of them.
  void drawn.scene;
  const outlines = beside.spots.flatMap((spot): Outline[] => {
    const at = placeOf(spot);
    return at ? [circle([at.x, at.y], 40), circle([at.x, at.y], 8)] : [];
  });
  const thing = found?.what === "thing" ? drawn.things.get(found.number) : undefined;
  const rings = beside.asks ? named.flatMap((number) => drawn.things.get(number) ?? []) : [];
  if (thing) rings.push(thing);
  view.outline([...outlines, ...rings.map(({ x, y }) => circle([x, y], 72, 24))]);
});

$effect(() => {
  view.showGhosts(
    beside.ghosts.flatMap(({ kind, typeId, owner, count, facing, at }) => {
      const type = offers.typeOf(kind, typeId, owner);
      const middle = placeOf(at);
      if (!type || !middle) return [];
      const standing = {
        facing,
        randomFacing: false,
        scaling: "set",
        scale: 1,
        variation: 0,
      } as const;
      return Array.from({ length: Math.min(count, mostGhosts) }, (_, index) => {
        // The first at the point itself and the others around it.
        const turn = (index * 2 * Math.PI) / Math.min(Math.max(count - 1, 1), mostGhosts - 1);
        const away = index === 0 ? 0 : 110;
        const x = middle.x + away * Math.cos(turn);
        const y = middle.y + away * Math.sin(turn);
        return ghostOf(type, spotAt(type, standing, [x, y]), view);
      }).filter((ghost) => ghost !== null);
    }),
  );
});

/** Where the work of the page is on the map. Once none of it is in view, the view goes there. */
const places = $derived(
  [...beside.names.map((script): MapSpot => ({ script })), ...beside.spots].flatMap(
    (spot) => placeOf(spot) ?? [],
  ),
);
$effect(() => {
  if (!drawn.ready || places.length === 0) return;
  const all = places;
  untrack(() => {
    if (all.some(isSeen)) return;
    const { distance } = view.camera;
    view.frame(around(all));
    // No nearer than the user looks from.
    if (view.camera.distance < distance) view.move({ ...view.camera, distance });
  });
});

$effect(() => () => {
  view.choose([]);
  view.mark([]);
  view.outline([]);
  view.showGhosts([]);
});

$effect(() => beside.over(pointed));

function isCamera(name: string): boolean {
  return drawn.scene?.cameras.some(({ ref }) => ref === name) ?? false;
}

function markOf(name: string): Mark[] {
  const { regions = [], cameras = [] } = drawn.scene ?? {};
  const region = regions.find(({ ref }) => ref === name);
  const camera = cameras.find(({ ref }) => ref === name);
  if (region) return [{ kind: "region", number: region.number }];
  return camera ? [{ kind: "camera", number: camera.number }] : [];
}

function placeOf(spot: MapSpot): { x: number; y: number } | null {
  if (!("script" in spot)) return spot;
  const number = things.get(spot.script);
  const [mark] = number === undefined ? markOf(spot.script) : [];
  if (number !== undefined) return describe({ what: "thing", number }, drawn);
  return mark ? describe({ what: "mark", mark }, drawn) : null;
}

/** Whether a point is among the ground at the view's corners. */
function isSeen({ x, y }: { x: number; y: number }): boolean {
  const { seen } = editor;
  let inside = false;
  for (const [index, [x1, y1]] of seen.entries()) {
    const [x2, y2] = seen.at(index - 1) ?? [x1, y1];
    if (y1 > y !== y2 > y && x < ((x2 - x1) * (y - y1)) / (y2 - y1) + x1) inside = !inside;
  }
  return inside;
}

function pointedOf(found: Found): Pointed | null {
  if (found.what === "ground") {
    const [x, y] = [Math.round(found.x), Math.round(found.y)];
    return { what: "point", script: "", name: "", typeId: "", x, y };
  }
  if (found.what === "thing") {
    const thing = drawn.things.get(found.number);
    if (!thing?.ref || thing.kind === "doodad" || thing.kind === "startLocation") return null;
    const { kind, ref, name, typeId, x, y } = thing;
    // Two of a type are told apart as World Editor does: Footman 0001.
    const number = /_(\d+)$/.exec(ref)?.[1] ?? "";
    return { what: kind, script: ref, name: `${name} ${number}`.trim(), typeId, x, y };
  }
  const { kind, number } = found.mark;
  const marks = (kind === "region" ? drawn.scene?.regions : drawn.scene?.cameras) ?? [];
  const mark = marks.find((each) => each.number === number);
  const at = describe(found, drawn);
  if (!mark?.ref || !at) return null;
  return { what: kind, script: mark.ref, name: mark.name, typeId: "", x: at.x, y: at.y };
}

/** What a click there would give. */
function under(event: PointerEvent): Found | null {
  const { takes } = beside;
  if (takes.length === 0) return null;
  const only = event.shiftKey && takes.includes("point") ? (["point"] as const) : takes;
  const picked = view.under(event);
  if (!picked) return null;
  const surface = view.surfaceUnder(event);
  return foundAt(surface ? { ...picked, ground: surface } : picked, only);
}

function onpointermove(event: PointerEvent): void {
  if (event.buttons !== 0) return;
  // At most once a frame: finding what is there draws the things once more.
  cancelAnimationFrame(frame);
  frame = requestAnimationFrame(() => {
    found = under(event);
  });
}

function onpointerup(event: PointerEvent): void {
  const from = pressed;
  pressed = null;
  if (event.button !== 0 || !from || isDragged(from, event)) return;
  const clicked = under(event);
  const thing = clicked && pointedOf(clicked);
  if (thing) beside.pick(thing);
}
</script>

<div class="relative h-full min-h-0 overflow-hidden bg-[#0d0d12]">
  <div
    class="h-full"
    style:cursor={pointed ? "pointer" : beside.asks ? "crosshair" : ""}
    role="application"
    aria-label={t("terrain.map")}
    {@attach view.attach}
    onpointerdown={(event) => {
      if (event.button === 0) pressed = { clientX: event.clientX, clientY: event.clientY };
    }}
    {onpointermove}
    {onpointerup}
    onpointerleave={() => {
      cancelAnimationFrame(frame);
      found = null;
    }}
    oncontextmenu={(event) => event.preventDefault()}
  ></div>
  <div class="pointer-events-none absolute top-2 left-2 flex max-w-[90%] flex-col items-start gap-1">
    {#each editor.notes as { text, warn } (text)}
      <p class="m-0 rounded-ui bg-panel/90 px-2 py-1 {warn ? 'text-warning' : 'text-muted'}">{text}</p>
    {/each}
  </div>
  {#if says}
    <p class="pointer-events-none absolute bottom-2 left-2 m-0 max-w-[90%] truncate rounded-ui bg-panel/90 px-2 py-1 text-normal" role="status">
      {says}
    </p>
  {/if}
</div>
