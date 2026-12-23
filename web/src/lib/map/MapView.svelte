<script lang="ts">
/**
 * The map view (the Terrain Editor button): the whole map drawn with WebGL2. It asks the app for the scene each time it
 * opens, so it shows the session's current objects. The mouse and keys are Blender's: a middle drag orbits, Shift with it pans, Ctrl with it zooms, the wheel zooms; the numpad's 1, 3 and 7
 * look from the front, right and top (Ctrl the opposite side), 2, 4, 6 and 8 orbit (Ctrl pans), 9 turns round, + and -
 * zoom; Home frames the map, the numpad's . the selection. The camera starts over player 1's start location, else the
 * map's middle.
 *
 * A click selects what is under the mouse, with World Editor's selection circle round it; the line at the bottom names it,
 * or what the mouse is over, with the name triggers use for it. In pick mode (`pickOnMap`, for the trigger editor) a
 * click on the asked kind answers, Esc cancels.
 *
 * What a left press does otherwise is the header's group of tools (terrainTools). The edits themselves go through
 * MapEdits, which keeps the scene in step with the app:
 * - Ground, Cliffs, Water: a drag is a brush stroke, one undo step; Shift turns the tool round.
 * - Select: a click chooses a placed thing, Shift adds or takes out, a drag from the ground chooses those in a box, a
 *   drag of a chosen thing moves them all; or a drag chooses a piece of the terrain, to copy with what stands on it. The
 *   things chosen have a gizmo (gizmo.ts): its arrows and square move them, its ring turns them, Ctrl in steps.
 * - Place: a click on the ground places the type chosen in the dock, shown under the mouse before; a drag of doodads
 *   places a trail of them. A click on a thing chooses it.
 * - Regions and Cameras: a drag on the ground draws a region, a drag of one moves it, and a drag of the chosen one's
 *   corner resizes it; a drag of a camera's cross moves what it looks at.
 * While something copied is being pasted, it follows the mouse and a click puts it down (Shift goes on pasting). A right
 * click on a thing opens its menu, a double click its properties; the arrows nudge the things chosen, or else pan.
 */

import {
  fileUrl,
  type Kind,
  terrainCamera,
  terrainCameraRemove,
  terrainClip,
  terrainClipArrange,
  terrainCopy,
  terrainMinimap,
  terrainPaste,
  terrainPathing,
  terrainPlace,
  terrainPlaceType,
  terrainRegion,
  terrainRegionRemove,
  terrainThing,
} from "../api.ts";
import type { MapAction } from "../app/keymap.ts";
import type {
  Arrangement,
  CameraMark,
  ClipView,
  MapRect,
  PlaceSpot,
  RegionMark,
} from "../bridge.gen.ts";
import { errorText } from "../errors.ts";
import { type TextKey, t } from "../text.ts";
import ContextMenu, { type MenuItem } from "../ui/ContextMenu.svelte";
import { framed, numpadView, orbited, panned, ray, type View, zoomed } from "./camera.ts";
import Gizmo from "./Gizmo.svelte";
import {
  dragged,
  type GizmoShape,
  gizmoShape,
  grabbed,
  type Handle,
  middleOf,
  type Pivot,
  turnedAbout,
} from "./gizmo.ts";
import { GlHost } from "./gl/host.ts";
import { MapRenderer } from "./gl/renderer.ts";
import { groundPoint } from "./groundRay.ts";
import LayersBar from "./LayersBar.svelte";
import Minimap from "./Minimap.svelte";
import { bytesOf, MapEdits } from "./mapEdits.svelte.ts";
import { mapLayers, nextGrid, nextPathing } from "./mapLayers.svelte.ts";
import { gamePicture } from "./minimap.ts";
import { answer, picking } from "./pick.svelte.ts";
import { cameraAt, choose, type Pick, type PickKind, regionAt } from "./picking.ts";
import { crowded, ghostOf, seeded, spotsIn } from "./placing.ts";
import {
  groundAt,
  type MapSceneView,
  type PlacedThing,
  surfaceAt,
  type Terrain,
  type ThingKind,
} from "./scene.ts";
import { areaOf, areaOutline, thingsInBox, thingsOn, toggled } from "./selecting.ts";
import {
  brushOutline,
  choosesThings,
  chosen,
  isBrushGroup,
  type MapActions,
  mapActions,
  terrainTools,
  toggleGroup,
} from "./terrainTools.svelte.ts";

type Props = {
  /** The graphics mode the map is drawn in: `sd`, `hd` or `de`. */
  mode: string;
  /** The session's terrain version (SessionState.terrainVersion): when it moves on, the terrain changed. */
  terrainVersion?: number;
  /** Runs an edit after those asked before it (the edit queue), so a save or close asked after it waits for it. */
  queued?: <T>(run: () => Promise<T>) => Promise<T>;
  /** Shows an object in the Object Editor. */
  onobject?: (kind: Kind, id: string) => void;
};

let { mode, terrainVersion = 0, queued = (run) => run(), onobject = () => {} }: Props = $props();

let canvas: HTMLCanvasElement | undefined = $state();
let status = $state<"loading" | "ready" | "failed">("loading");
let failure = $state("");
let problems = $state<string[]>([]);
let software = $state(false);
/** What the mouse is over, and what a click selected with no group of tools on. */
let hovered = $state<Pick | null>(null);
let selected = $state<Pick | null>(null);
let menu = $state.raw<{ x: number; y: number; items: MenuItem[] } | null>(null);
/** The ground at the canvas's corners, for the minimap. */
let seen = $state.raw<[number, number][]>([]);

/** The game's own camera looks down 56 degrees from 1650 away (angle of attack 304). */
const pitch = (56 * Math.PI) / 180;
/** How near the mouse must be to a camera's target to pick it, in world units. */
const cameraReach = 96;
/** The most things drawn half transparent under the mouse. */
const mostGhosts = 500;
let view: View = { x: 0, y: 0, z: 0, distance: 1650, yaw: 0, pitch };
let frame = 0;
let hoverFrame = 0;
/** Goes up to read the scene again (after a change of the map's tiles or size). */
let reloads = $state(0);
/** Whether the next read of the scene is a reload, which keeps the view and what is chosen. */
let keepView = false;

const edits = new MapEdits({
  mode: () => mode,
  version: () => terrainVersion,
  queued: (run) => queued(run),
  near: () => [view.x, view.y],
  reload: () => {
    keepView = true;
    reloads++;
  },
});

const free = $derived(picking.kind === null);
const pasting = $derived(free && terrainTools.pasting);
const editing = $derived(free && !pasting && isBrushGroup(terrainTools.group));
const placing = $derived(free && !pasting && terrainTools.group === "place");
const selecting = $derived(free && !pasting && terrainTools.group === "select");
const marking = $derived(
  free && !pasting && (terrainTools.group === "regions" || terrainTools.group === "cameras"),
);

/** Whether the things chosen have the gizmo: not while a click places more, which its parts would take. */
const hasGizmo = $derived(
  chosen.things.length > 0 &&
    ((selecting && terrainTools.selects === "things") || (placing && !chosen.type)),
);

/** What a press of the mouse has begun; one at a time. */
type Gesture =
  /** A middle drag: what it does, chosen when it starts (Blender's: Shift pans, Ctrl zooms, else it orbits). */
  | { does: "orbit" | "pan" | "zoom"; x: number; y: number }
  /** A press that selects where it is let go. */
  | { does: "press"; x: number; y: number }
  /** A press on a chosen thing, which a drag turns into a move of all chosen. */
  | {
      does: "carry";
      x: number;
      y: number;
      from: [number, number];
      number: number;
      by: [number, number] | null;
    }
  /** A drag of a part of the gizmo: where it was held, about the gizmo's middle, and what it has done so far. */
  | {
      does: "gizmo";
      handle: Handle;
      pivot: Pivot;
      from: [number, number];
      by: [number, number];
      turn: number;
    }
  /** A drag round things on the screen, in the canvas's own pixels; `adds` with Shift. */
  | { does: "box"; x: number; y: number; adds: boolean }
  /** A drag over a piece of the terrain. */
  | { does: "area"; from: [number, number] }
  /** Things to be placed when the button is let go. */
  | { does: "plant"; spots: Required<PlaceSpot>[] }
  /** Drawing a region, moving one or a camera, or resizing a region. `rect` is what it started as, or the corner that
   * stays (a resize's, as left = right). */
  | {
      does: "draw" | "move" | "resize";
      number: number;
      from: [number, number];
      to: [number, number];
      rect: [number, number, number, number];
    };
let gesture: Gesture | null = null;
/** The gizmo as the page shows it, and the part of it being dragged. */
let gizmo = $state.raw<GizmoShape | null>(null);
let held = $state<Handle | null>(null);
/** The box a drag draws, as the page shows it. */
let box = $state<{ left: number; top: number; width: number; height: number } | null>(null);

// The view's camera in the game's terms, and back: the game turns from east and tilts below 360.
const degrees = (radians: number) => (radians * 180) / Math.PI;
const radians = (value: number) => (value * Math.PI) / 180;
function aimOf(view: View): { rotation: number; angleOfAttack: number; distance: number } {
  return {
    rotation: 90 - degrees(view.yaw),
    angleOfAttack: 360 - degrees(view.pitch),
    distance: view.distance,
  };
}

const numbers = () => chosen.things.map((thing) => thing.number);
/** The things chosen whose size and height can be set. */
const doodads = () =>
  chosen.things
    .filter((thing) => thing.kind === "Doodad" || thing.kind === "Destructable")
    .map((thing) => thing.number);

// What the docks, the dialogs, the header and the keys ask of the map goes through the view, which draws it.
const actions: MapActions = {
  run,
  things: (change) => edits.things(change),
  whole: (change) => edits.whole(change),
  mark: (kind, change) => edits.mark(kind, change),
  choose: (chosenNumbers) => edits.choose(chosenNumbers),
  chooseMark: (kind, number) => edits.chooseMark(kind, number),
  scene: () => edits.scene,
  arrange,
  copy: () => void copy(),
  cut: () =>
    void copy().then((copied) => {
      if (copied) actions.remove();
    }),
  paste: () => void startPaste(),
  remove: () => {
    const { mark } = terrainTools;
    if (marking && mark) {
      void edits
        .mark(mark.kind, () =>
          mark.kind === "region"
            ? terrainRegionRemove(mark.number)
            : terrainCameraRemove(mark.number),
        )
        .then((refused) => refused || edits.chooseMark(mark.kind, 0));
    } else if (chosen.things.length > 0) {
      void edits
        .things(() => terrainThing.remove(numbers()))
        .then((refused) => refused || edits.choose([]));
    }
  },
  frame: frameChosen,
  newCamera: () =>
    void edits.mark("camera", () =>
      terrainCamera({ number: 0, x: view.x, y: view.y, ...aimOf(view), name: null }),
    ),
  aimCamera: () => {
    const { mark } = terrainTools;
    if (mark?.kind === "camera") {
      void edits.mark("camera", () =>
        terrainCamera({ number: mark.number, x: view.x, y: view.y, ...aimOf(view) }),
      );
    }
  },
  lookThrough: () => {
    const { mark } = terrainTools;
    if (mark?.kind !== "camera") return;
    const { x, y, distance, rotation, angleOfAttack } = mark.camera;
    move({
      x,
      y,
      z: 0,
      distance,
      yaw: radians(90 - rotation),
      pitch: Math.min(
        Math.max(radians(360 - angleOfAttack), -Math.PI / 2 + 0.001),
        Math.PI / 2 - 0.001,
      ),
    });
  },
  minimap: async () => {
    const { renderer, scene } = edits;
    const whole = mapRect();
    if (!renderer || !scene || !whole) return t("mapView.loading");
    const pixels = gamePicture(renderer.picture(1024), whole, scene.bounds?.playable ?? whole);
    const were = numbers();
    const refused = await edits.things(() => terrainMinimap(pixels));
    if (!refused) edits.choose(were);
    return refused;
  },
};
$effect(() => {
  mapActions.now = actions;
  return () => {
    if (mapActions.now === actions) mapActions.now = null;
  };
});

function run(action: MapAction): void {
  switch (action) {
    case "selectThings":
      if (terrainTools.group !== "select") toggleGroup("select");
      break;
    case "selectAll":
      selectAll();
      break;
    case "cutThings":
      actions.cut();
      break;
    case "turnThing":
      if (pasting) arrange("Left");
      else if (chosen.things.length > 0) void edits.things(() => terrainThing.turn(numbers(), 45));
      break;
    case "thingProperties":
      if (chosen.things.length > 0) terrainTools.dialog = "properties";
      break;
    case "raiseThing":
    case "lowerThing":
      if (doodads().length > 0)
        void edits.things(() => terrainThing.lift(doodads(), action === "raiseThing" ? 16 : -16));
      break;
    case "growThing":
    case "shrinkThing": {
      const by = action === "growThing" ? 1.1 : 1 / 1.1;
      if (doodads().length > 0)
        void edits.things(() => terrainThing.resize(doodads(), [by, by, by], true));
      break;
    }
    case "nextGrid":
      nextGrid();
      break;
    case "nextPathing":
      nextPathing();
      break;
  }
}

function selectAll(): void {
  const { scene, terrain } = edits;
  if (!scene || !terrain) return;
  if (terrainTools.group === "select" && terrainTools.selects === "area") {
    terrainTools.area = { left: 0, bottom: 0, right: terrain.columns - 1, top: terrain.rows - 1 };
    return;
  }
  if (!choosesThings(terrainTools.group)) toggleGroup("select");
  const { kinds } = mapLayers.now;
  edits.choose(scene.things.filter((thing) => kinds.has(thing.kind)).map((thing) => thing.number));
}

// Copying and pasting.

/** What was copied, about its middle, while it is being pasted. */
let clip = $state.raw<ClipView | null>(null);

async function copy(): Promise<boolean> {
  const { scene, terrain } = edits;
  if (!scene || !terrain) return false;
  const area = terrainTools.group === "select" && terrainTools.selects === "area";
  if (area ? !terrainTools.area : chosen.things.length === 0) return false;
  edits.refused = "";
  try {
    if (area && terrainTools.area)
      await terrainCopy(thingsOn(scene.things, terrain, terrainTools.area), terrainTools.area);
    else await terrainCopy(numbers(), null);
    return true;
  } catch (error) {
    edits.refused = errorText(error);
    return false;
  }
}

async function startPaste(): Promise<void> {
  edits.refused = "";
  try {
    clip = await terrainClip(mode);
    if (!clip) edits.refused = t("app.terrain.nothingCopied");
    if (clip && !choosesThings(terrainTools.group)) toggleGroup("select");
    terrainTools.pasting = clip !== null;
  } catch (error) {
    edits.refused = errorText(error);
  }
}

function arrange(how: Arrangement): void {
  if (!pasting) {
    if (chosen.things.length > 0) void edits.things(() => terrainThing.arrange(numbers(), how));
    return;
  }
  void terrainClipArrange(how).then(startPaste, (error) => {
    edits.refused = errorText(error);
  });
}

/** Where the middle of what is pasted goes for the mouse at `at`: the nearest that fits the corners, with terrain. */
function pasteAt(at: [number, number], copied: ClipView, terrain: Terrain): [number, number] {
  const near = (value: number, start: number, count: number) => {
    const half = (count - 1) / 2;
    return start + (Math.round((value - start) / 128 - half) + half) * 128;
  };
  return copied.columns > 0
    ? [near(at[0], terrain.left, copied.columns), near(at[1], terrain.bottom, copied.rows)]
    : at;
}

function paste(at: [number, number], again: boolean): void {
  if (!again) terrainTools.pasting = false;
  const parts = { ...terrainTools.parts };
  void edits.whole(() => terrainPaste({ x: at[0], y: at[1], mode, parts }));
}

// Placing.

/** What the next click leaves to chance, the same while the mouse moves. */
let seed = Math.floor(Math.random() * 2 ** 32);
/** The mouse's place on the ground, where what is placed or pasted is shown; null off the map. */
let pointed: [number, number] | null = null;

$effect(() => {
  const { kind, type, owner } = terrainTools.place;
  const typeId = kind === "StartLocation" ? "sloc" : type;
  chosen.type = null;
  if (terrainTools.group !== "place" || !typeId) return;
  let gone = false;
  terrainPlaceType({ kind, typeId, owner, mode }).then(
    (read) => {
      if (!gone) chosen.type = read;
    },
    (error) => {
      if (!gone) edits.refused = errorText(error);
    },
  );
  return () => {
    gone = true;
  };
});

/** Whether a drag places a trail of the kind, and a brush several at once. */
const trails = () =>
  terrainTools.place.kind === "Doodad" || terrainTools.place.kind === "Destructable";

/** Where a click at `at` puts things of the type chosen, but for those too near what this drag already put. */
function spotsAt(at: [number, number]): Required<PlaceSpot>[] {
  const { type } = chosen;
  if (!type) return [];
  const size = trails() ? terrainTools.placeSize : 1;
  const { standing, shape } = terrainTools;
  const planted = gesture?.does === "plant" ? gesture.spots : [];
  return spotsIn(type, standing, at[0], at[1], shape, size, seeded(seed)).filter(
    (spot) => !crowded(type, planted, spot),
  );
}

/** Shows what a click here would place or paste, and what a drag has placed or moved so far. */
function showGhost(): void {
  const { renderer, terrain } = edits;
  if (!renderer || !terrain) return;
  const at = pointed;
  const ground = terrain;
  if (pasting && clip) {
    const [x, y] = at ? pasteAt(at, clip, ground) : [0, 0];
    const things = at && terrainTools.parts.things ? clip.things.slice(0, mostGhosts) : [];
    renderer.setGhost(
      things.map((thing) => {
        const [px, py] = [x + thing.x, y + thing.y];
        return { ...thing, x: px, y: py, z: groundAt(ground, px, py) + thing.z };
      }),
    );
    const [w, h] = [clip.columns * 64, clip.rows * 64];
    renderer.setBrush(at && clip.columns > 0 ? rectangle([x - w, y - h, x + w, y + h]) : null);
  } else if (gesture?.does === "carry" || gesture?.does === "gizmo") {
    renderer.setGhost(
      carried()?.map((thing, index) => {
        const was = chosen.things[index] ?? thing;
        const over = was.z - groundAt(ground, was.x, was.y);
        return { ...thing, z: groundAt(ground, thing.x, thing.y) + over };
      }) ?? null,
    );
  } else if (placing && chosen.type) {
    const { type } = chosen;
    const planted = gesture?.does === "plant" ? gesture.spots : [];
    // Over a thing a click chooses it instead.
    const next =
      at && (gesture?.does === "plant" || !hovered?.typeId || brushes()) ? spotsAt(at) : [];
    renderer.setGhost(
      type.samples.length > 0
        ? [...planted, ...next].slice(-mostGhosts).map((spot) => ghostOf(type, spot, ground))
        : null,
    );
  } else {
    renderer.setGhost(null);
  }
}

/** The things chosen where the drag under way takes them, the first of them when they are many; null for nowhere yet. */
function carried(): PlacedThing[] | null {
  const things = chosen.things.slice(0, mostGhosts);
  if (gesture?.does === "gizmo" && gesture.turn !== 0) {
    const { pivot, turn } = gesture;
    // One thing alone turns where it stands, which its box's middle is.
    return things.map((thing) => turnedAbout(thing, [pivot[0], pivot[1]], turn));
  }
  const by = gesture?.does === "carry" || gesture?.does === "gizmo" ? gesture.by : null;
  if (!by || (by[0] === 0 && by[1] === 0)) return null;
  return things.map((thing) => ({ ...thing, x: thing.x + by[0], y: thing.y + by[1] }));
}

/** Whether a click plants a brush of things, whatever is under the mouse. */
const brushes = () => trails() && terrainTools.placeSize > 1;

$effect(() => {
  void [clip, chosen.type, pasting, placing, edits.renderer, { ...terrainTools.standing }];
  void [terrainTools.placeSize, terrainTools.shape, terrainTools.parts.things];
  showGhost();
});

/** The pick kinds, each with its name's key, in the order the menu lists them. */
const kindNames: Record<PickKind, TextKey> = {
  unit: "mapView.kind.unit",
  item: "mapView.kind.item",
  destructable: "mapView.kind.destructable",
  doodad: "mapView.kind.doodad",
  startLocation: "mapView.kind.startLocation",
  region: "mapView.kind.region",
  camera: "mapView.kind.camera",
  point: "mapView.kind.point",
};

/** The host made last, whatever the mode: when the view goes, its context goes back to the browser. */
let lastHost: GlHost | null = null;
$effect(() => {
  if (!canvas) return;
  return () => lastHost?.stop(true);
});

$effect(() => {
  const shown = mode;
  const target = canvas;
  void reloads;
  if (!target) return;
  let host: GlHost | null = null;
  const stop = new AbortController();
  void open(shown, target, stop.signal, (made) => {
    host = made;
    lastHost = made;
  });
  const resize = new ResizeObserver(() => sizeCanvas(target));
  resize.observe(target);
  return () => {
    stop.abort();
    resize.disconnect();
    host?.stop();
    if (frame) cancelAnimationFrame(frame);
    if (hoverFrame) cancelAnimationFrame(hoverFrame);
    frame = 0;
    hoverFrame = 0;
  };
});

// The things chosen, or the one a click selected with no group of tools on, have a selection circle; a selected region or
// camera is drawn white.
const circled = $derived.by((): readonly PlacedThing[] => {
  if (chosen.things.length > 0 || !selected || selected.typeId === null) return chosen.things;
  const { ref, x, y } = selected;
  return (edits.scene?.things ?? []).filter((thing) =>
    ref ? ref === thing.ref : x === thing.x && y === thing.y,
  );
});
$effect(() => {
  edits.renderer?.setSelection(circled);
});

$effect(() => {
  void [hasGizmo, chosen.things, edits.renderer];
  placeGizmo();
});

const markRef = $derived.by(() => {
  const { mark } = terrainTools;
  if (mark) return mark.kind === "region" ? mark.region.ref : mark.camera.ref;
  return selected && (selected.kind === "region" || selected.kind === "camera")
    ? selected.ref
    : null;
});
$effect(() => {
  edits.renderer?.selectMark(markRef);
});

$effect(() => {
  edits.renderer?.setLayers(mapLayers.now);
});

$effect(() => {
  const { bounds, fog } = edits.scene ?? {};
  edits.renderer?.setBounds(bounds?.playable ?? null, bounds?.camera ?? null);
  edits.renderer?.setFog(fog ? { ...fog, colour: fog.color } : null);
});

// The pathing is worked out from the whole map, so it is asked for again after each change while it shows.
const showsPathing = $derived(
  mapLayers.now.pathing !== undefined && mapLayers.now.pathing !== "none",
);
$effect(() => {
  const { renderer, changes } = edits;
  void changes;
  if (!renderer || !showsPathing) return;
  let gone = false;
  terrainPathing().then(
    ({ columns, rows, cells }) => {
      if (!gone) renderer.setPathing({ columns, rows, cells: bytesOf(cells) });
    },
    (error) => {
      if (!gone) edits.refused = errorText(error);
    },
  );
  return () => {
    gone = true;
  };
});

/** The outline at rest: the piece of terrain chosen, else none. */
function restBrush(): void {
  const { renderer, terrain } = edits;
  const { area } = terrainTools;
  const shows = selecting && terrainTools.selects === "area" && area && terrain;
  renderer?.setBrush(shows ? areaOutline(terrain, area) : null);
}
$effect(() => {
  void [editing, pasting];
  restBrush();
});

// An undo or redo of the terrain: redraw what it changed (not while a change of this view's is under way).
$effect(() => {
  if (edits.isBehind(terrainVersion)) void edits.catchUp();
});

// A stroke's repeat stops with the view, and lets the edit queue go.
$effect(() => () => edits.stop());

async function open(
  shown: string,
  target: HTMLCanvasElement,
  signal: AbortSignal,
  keep: (host: GlHost) => void,
): Promise<void> {
  const reloading = keepView;
  keepView = false;
  status = "loading";
  problems = [];
  const started = performance.now();
  try {
    const read = await edits.read(shown, signal);
    if (!read) return;
    const { scene, terrain: grid } = read;
    problems = scene.problems;
    edits.scene = scene;
    if (!grid) {
      status = "ready";
      return;
    }
    console.info(`[timing] map scene ${Math.round(performance.now() - started)} ms`);
    edits.terrain = grid;
    view = reloading ? { ...view, z: groundAt(grid, view.x, view.y) } : start(scene, grid);
    edits.chooseAgain();
    sizeCanvas(target);
    keep(
      new GlHost(target, (gl) => {
        software = softwareRenderer(gl);
        const renderer = new MapRenderer(
          gl,
          edits.scene ?? scene,
          grid,
          (path) => fileUrl(path, shown),
          redraw,
          (what, ms) => {
            console.info(`[timing] map ${what} ${Math.round(ms)} ms`);
            edits.changes++;
          },
          [view.x, view.y],
        );
        edits.renderer = renderer;
        redraw();
        return () => {
          renderer.dispose();
          if (edits.renderer === renderer) edits.renderer = null;
        };
      }),
    );
    look();
    status = "ready";
  } catch (error) {
    if (signal.aborted) return;
    failure = errorText(error);
    status = "failed";
  }
}

/** Over player 1's start location, else the map's middle. */
function start(read: MapSceneView, grid: Terrain): View {
  const home = read.things.find((thing) => thing.kind === "StartLocation" && thing.player === 0);
  const x = home?.x ?? grid.left + ((grid.columns - 1) * 128) / 2;
  const y = home?.y ?? grid.bottom + ((grid.rows - 1) * 128) / 2;
  return { x, y, z: groundAt(grid, x, y), distance: 1650, yaw: 0, pitch };
}

/** Whether WebView2 draws without the graphics card (Chrome's software renderers), which is slow. */
function softwareRenderer(gl: WebGL2RenderingContext): boolean {
  const info = gl.getExtension("WEBGL_debug_renderer_info");
  const name = String(gl.getParameter(info ? info.UNMASKED_RENDERER_WEBGL : gl.RENDERER) ?? "");
  return /swiftshader|basic render|llvmpipe|software/i.test(name);
}

function sizeCanvas(target: HTMLCanvasElement): void {
  const scale = window.devicePixelRatio || 1;
  const width = Math.max(1, Math.round(target.clientWidth * scale));
  const height = Math.max(1, Math.round(target.clientHeight * scale));
  if (target.width !== width || target.height !== height) {
    target.width = width;
    target.height = height;
  }
  redraw();
  look();
  placeGizmo();
}

function redraw(): void {
  if (frame) return;
  frame = requestAnimationFrame((now) => {
    frame = 0;
    const { renderer } = edits;
    if (!canvas || !renderer) return;
    renderer.draw(view, canvas.width, canvas.height, now);
    // Animations and water keep the scene drawing, a frame at a time.
    if (renderer.moving) redraw();
  });
}

/** Moves the camera and keeps it looking at the ground. */
function move(next: View): void {
  const { terrain } = edits;
  view = terrain ? { ...next, z: groundAt(terrain, next.x, next.y) } : next;
  look();
  placeGizmo();
  redraw();
}

/** The gizmo's middle: the things' own, at the height of what they stand on. */
function pivotOf(terrain: Terrain, by: readonly [number, number] = [0, 0]): Pivot {
  const middle = middleOf(chosen.things);
  const [x, y] = [middle[0] + by[0], middle[1] + by[1]];
  return [x, y, surfaceAt(terrain, x, y)];
}

/** Puts the gizmo where the things chosen are on the screen, or where a drag has taken them. */
function placeGizmo(): void {
  const { terrain } = edits;
  if (!canvas || !terrain || !hasGizmo) {
    gizmo = null;
    return;
  }
  const { clientWidth: width, clientHeight: height } = canvas;
  if (gesture?.does === "gizmo" && gesture.handle === "turn") {
    const { pivot, from, turn } = gesture;
    const began = Math.atan2(from[1], from[0]);
    gizmo = gizmoShape(view, width, height, pivot, [began, began + turn]);
    return;
  }
  const by = gesture?.does === "carry" || gesture?.does === "gizmo" ? gesture.by : null;
  gizmo = gizmoShape(view, width, height, pivotOf(terrain, by ?? undefined));
}

/** Where the mouse holds a part of the gizmo, about its middle. */
function gripOf(
  handle: Handle,
  pivot: Pivot,
  event: { clientX: number; clientY: number },
): [number, number] | null {
  if (!canvas) return null;
  const [px, py] = pixel(event);
  return grabbed(handle, view, canvas.width, canvas.height, px, py, pivot);
}

/** A press on a part of the gizmo; the canvas follows the drag from there, as any other. */
function pressGizmo(handle: Handle, event: PointerEvent): void {
  if (event.button !== 0) {
    onpointerdown(event);
    return;
  }
  menu = null;
  // The keys stay with the map.
  event.preventDefault();
  canvas?.focus();
  const { terrain } = edits;
  // One change at a time: what the last one moved is not where it was.
  if (!terrain || edits.busy) return;
  const pivot = pivotOf(terrain);
  const from = gripOf(handle, pivot, event);
  if (!from) return;
  gesture = { does: "gizmo", handle, pivot, from, by: [0, 0], turn: 0 };
  held = handle;
  canvas?.setPointerCapture(event.pointerId);
}

/** Works out the ground the view shows, for the minimap. */
function look(): void {
  const { terrain } = edits;
  if (!canvas || !terrain || !mapLayers.minimap) return;
  const { width, height } = canvas;
  const target = { x: view.x, y: view.y };
  const reach = view.distance * 4;
  seen = (
    [
      [0, 0],
      [width, 0],
      [width, height],
      [0, height],
    ] as const
  ).map(([px, py]) => {
    const { origin, direction } = ray(view, width, height, px, py);
    // Where the ray meets the height looked at; a corner above the horizon shows as far as the view reaches.
    const down = direction[2] < -0.05 ? (view.z - origin[2]) / direction[2] : reach;
    const far = Math.min(down, reach);
    const x = origin[0] + direction[0] * far;
    const y = origin[1] + direction[1] * far;
    return Number.isFinite(x + y) ? [x, y] : [target.x, target.y];
  });
}

/** World units a pixel moves at the camera's target. */
function perPixel(): number {
  return (2 * view.distance * Math.tan(Math.PI / 6)) / Math.max(canvas?.clientHeight ?? 1, 1);
}

/** The mouse in the canvas's own pixels. */
function pixel(event: { clientX: number; clientY: number }): [number, number] {
  if (!canvas) return [0, 0];
  const at = canvas.getBoundingClientRect();
  const scale = canvas.width / Math.max(at.width, 1);
  return [(event.clientX - at.left) * scale, (event.clientY - at.top) * scale];
}

/** What is under the mouse, as a click would pick it. */
function under(event: { clientX: number; clientY: number }): Pick | null {
  const { renderer, scene, terrain } = edits;
  if (!canvas || !renderer || !scene || !terrain) return null;
  const [px, py] = pixel(event);
  const number = renderer.pickAt(view, canvas.width, canvas.height, px, py);
  const thing = number > 0 ? (scene.things[number - 1] ?? null) : null;
  const { origin, direction } = ray(view, canvas.width, canvas.height, px, py);
  const point = groundPoint(terrain, origin, direction);
  const layers = mapLayers.now;
  const region = point && layers.regions ? regionAt(scene.regions, point[0], point[1]) : null;
  const camera =
    point && layers.cameras ? cameraAt(scene.cameras, point[0], point[1], cameraReach) : null;
  return choose({ thing, region, camera, point }, picking.kind);
}

/** The number of the placed thing under the mouse; 0 for none. */
function thingUnder(event: { clientX: number; clientY: number }): number {
  if (!canvas || !edits.renderer) return 0;
  const [px, py] = pixel(event);
  return edits.renderer.pickAt(view, canvas.width, canvas.height, px, py);
}

/** The ground under the mouse, as x and y; null off the map. */
function groundUnder(event: { clientX: number; clientY: number }): [number, number] | null {
  if (!canvas || !edits.terrain) return null;
  const [px, py] = pixel(event);
  const { origin, direction } = ray(view, canvas.width, canvas.height, px, py);
  const point = groundPoint(edits.terrain, origin, direction);
  return point ? [point[0], point[1]] : null;
}

function onwheel(event: WheelEvent): void {
  event.preventDefault();
  move(zoomed(view, -Math.sign(event.deltaY)));
}

function showBrush(at: [number, number] | null): void {
  const { renderer, terrain } = edits;
  if (!renderer || !terrain) return;
  const { shape, size, tool } = terrainTools;
  renderer.setBrush(
    at
      ? brushOutline(terrain.left, terrain.bottom, at[0], at[1], shape, size, tool === "Ramp")
      : null,
  );
}

function rectangle([l, b, r, top]: [number, number, number, number]): [number, number][] {
  return [
    [l, b],
    [r, b],
    [r, top],
    [l, top],
  ];
}

function mapRect(): MapRect | null {
  const { terrain } = edits;
  if (!terrain) return null;
  const { left, bottom, columns, rows } = terrain;
  return { left, bottom, right: left + (columns - 1) * 128, top: bottom + (rows - 1) * 128 };
}

function frameChosen(): void {
  const { mark } = terrainTools;
  if (mark?.kind === "region") {
    const { left, bottom, right, top } = mark.region;
    move(framed(view, left, bottom, right, top));
    return;
  }
  const points: { x: number; y: number }[] = mark ? [mark.camera] : [...chosen.things];
  if (points.length === 0) return;
  const [xs, ys] = [points.map((each) => each.x), points.map((each) => each.y)];
  const least = (all: number[]) => all.reduce((a, b) => Math.min(a, b));
  const most = (all: number[]) => all.reduce((a, b) => Math.max(a, b));
  const next = framed(view, least(xs), least(ys), most(xs), most(ys));
  move({ ...next, distance: Math.max(next.distance, Math.min(view.distance, 900)) });
}

function cameraArgs(number: number, camera: CameraMark) {
  const { x, y, rotation, angleOfAttack, distance } = camera;
  return { number, x, y, rotation, angleOfAttack, distance };
}

/** The rectangle a drag in the Regions group makes, as left, bottom, right, top. */
function shapedRect(
  drag: Extract<Gesture, { does: "draw" | "move" | "resize" }>,
): [number, number, number, number] {
  const [x, y] = drag.to;
  if (drag.does === "draw") return [drag.from[0], drag.from[1], x, y];
  if (drag.does === "resize") return [drag.rect[0], drag.rect[1], x, y];
  const [dx, dy] = [x - drag.from[0], y - drag.from[1]];
  return [drag.rect[0] + dx, drag.rect[1] + dy, drag.rect[2] + dx, drag.rect[3] + dy];
}

// What a press begins in each group.

function pressMark(at: [number, number], scene: MapSceneView): Gesture | null {
  if (terrainTools.group === "cameras") {
    const camera = cameraAt(scene.cameras, at[0], at[1], Math.max(cameraReach, perPixel() * 12));
    const number = camera ? scene.cameras.indexOf(camera) + 1 : 0;
    edits.chooseMark("camera", number);
    if (!camera) return null;
    const rect: [number, number, number, number] = [camera.x, camera.y, camera.x, camera.y];
    return { does: "move", number, from: at, to: at, rect };
  }
  // The chosen region's corner, near enough, resizes it from the corner across.
  const reach = Math.max(48, perPixel() * 10);
  const { mark } = terrainTools;
  if (mark?.kind === "region") {
    const { left, bottom, right, top } = mark.region;
    for (const [cx, cy, ox, oy] of [
      [left, bottom, right, top],
      [right, bottom, left, top],
      [left, top, right, bottom],
      [right, top, left, bottom],
    ] as const) {
      if (Math.hypot(at[0] - cx, at[1] - cy) <= reach)
        return { does: "resize", number: mark.number, from: at, to: at, rect: [ox, oy, ox, oy] };
    }
  }
  const region: RegionMark | null = regionAt(scene.regions, at[0], at[1]);
  const number = region ? scene.regions.indexOf(region) + 1 : 0;
  edits.chooseMark("region", number);
  return region
    ? {
        does: "move",
        number,
        from: at,
        to: at,
        rect: [region.left, region.bottom, region.right, region.top],
      }
    : { does: "draw", number: 0, from: at, to: at, rect: [at[0], at[1], at[0], at[1]] };
}

/** A press on a placed thing: Shift or Ctrl adds it to those chosen or takes it out; else a drag moves them. */
function pressThing(event: PointerEvent, number: number): Gesture | null {
  if (event.shiftKey || event.ctrlKey) {
    edits.choose(toggled(numbers(), [number]));
    return null;
  }
  if (!numbers().includes(number)) edits.choose([number]);
  const thing = edits.scene?.things[number - 1];
  const from = groundUnder(event) ?? (thing ? [thing.x, thing.y] : [0, 0]);
  return { does: "carry", x: event.clientX, y: event.clientY, from, number, by: null };
}

function pressLeft(event: PointerEvent): Gesture | null {
  const at = groundUnder(event);
  const adds = event.shiftKey || event.ctrlKey;
  if (pasting) {
    if (at) paste(at, event.shiftKey);
    return null;
  }
  if (editing) {
    if (at) edits.startStroke(at, event.shiftKey);
    return null;
  }
  if (marking) return at && edits.scene ? pressMark(at, edits.scene) : null;
  if (selecting && terrainTools.selects === "area") {
    terrainTools.area = null;
    return at ? { does: "area", from: at } : null;
  }
  if (selecting || placing) {
    const number = placing && brushes() && chosen.type ? 0 : thingUnder(event);
    if (number > 0) return pressThing(event, number);
  }
  if (placing && chosen.type) {
    if (!at) return null;
    const spots = spotsAt(at);
    seed++;
    return { does: "plant", spots };
  }
  if (selecting || placing) return { does: "box", x: event.clientX, y: event.clientY, adds };
  return { does: "press", x: event.clientX, y: event.clientY };
}

function onpointerdown(event: PointerEvent): void {
  menu = null;
  if (event.button === 0) {
    gesture = pressLeft(event);
    if (gesture ? gesture.does !== "press" : edits.stroking)
      canvas?.setPointerCapture(event.pointerId);
    return;
  }
  if (event.button !== 1) return;
  event.preventDefault();
  canvas?.setPointerCapture(event.pointerId);
  const does = event.shiftKey ? "pan" : event.ctrlKey ? "zoom" : "orbit";
  gesture = { does, x: event.clientX, y: event.clientY };
}

/** Takes the gesture under way to the mouse; false when none follows it. */
function follow(event: PointerEvent): boolean {
  const { renderer, terrain } = edits;
  switch (gesture?.does) {
    case "orbit":
    case "pan":
    case "zoom": {
      const [dx, dy] = [event.clientX - gesture.x, event.clientY - gesture.y];
      gesture = { ...gesture, x: event.clientX, y: event.clientY };
      if (gesture.does === "orbit") move(orbited(view, dx, dy));
      else if (gesture.does === "pan") move(panned(view, -dx * perPixel(), dy * perPixel()));
      else move(zoomed(view, -dy / 40));
      return true;
    }
    case "carry": {
      const far = Math.hypot(event.clientX - gesture.x, event.clientY - gesture.y);
      const at = groundUnder(event);
      if (at && (gesture.by || far >= 4))
        gesture.by = [at[0] - gesture.from[0], at[1] - gesture.from[1]];
      showGhost();
      placeGizmo();
      return true;
    }
    case "gizmo": {
      const { handle, pivot, from } = gesture;
      const to = gripOf(handle, pivot, event);
      if (to) gesture = { ...gesture, ...dragged(handle, from, to, event.ctrlKey) };
      showGhost();
      placeGizmo();
      return true;
    }
    case "box": {
      const at = canvas?.getBoundingClientRect();
      if (!at) return true;
      const [x, y] = [Math.min(gesture.x, event.clientX), Math.min(gesture.y, event.clientY)];
      const width = Math.abs(event.clientX - gesture.x);
      const height = Math.abs(event.clientY - gesture.y);
      box = { left: x - at.left, top: y - at.top, width, height };
      return true;
    }
    case "area": {
      const at = groundUnder(event);
      if (at && terrain) terrainTools.area = areaOf(terrain, gesture.from, at);
      return true;
    }
    case "plant": {
      const at = groundUnder(event);
      pointed = null;
      if (at && trails()) {
        const more = spotsAt(at);
        if (more.length > 0) {
          gesture.spots.push(...more);
          seed++;
        }
      }
      showGhost();
      return true;
    }
    case "draw":
    case "move":
    case "resize": {
      const at = groundUnder(event);
      if (at) gesture.to = at;
      const [x, y] = gesture.to;
      if (terrainTools.group !== "cameras") renderer?.setBrush(rectangle(shapedRect(gesture)));
      else if (terrain)
        renderer?.setBrush(brushOutline(terrain.left, terrain.bottom, x, y, "Circle", 1));
      return true;
    }
    default:
      return false;
  }
}

function onpointermove(event: PointerEvent): void {
  if (follow(event)) return;
  const at = editing || pasting || placing ? groundUnder(event) : null;
  pointed = at;
  if (editing) {
    showBrush(at);
    if (at) edits.strokeTo(at);
  }
  // What is under the mouse, once a frame.
  const { clientX, clientY } = event;
  if (hoverFrame) cancelAnimationFrame(hoverFrame);
  hoverFrame = requestAnimationFrame(() => {
    hoverFrame = 0;
    hovered = pasting ? null : under({ clientX, clientY });
    if (pasting || placing) showGhost();
  });
}

function endMark(drag: Extract<Gesture, { does: "draw" | "move" | "resize" }>): void {
  if (Math.hypot(drag.to[0] - drag.from[0], drag.to[1] - drag.from[1]) < 16) return;
  if (terrainTools.group === "cameras") {
    const camera = edits.scene?.cameras[drag.number - 1];
    if (!camera) return;
    void edits.mark("camera", () =>
      terrainCamera({ ...cameraArgs(drag.number, camera), x: drag.to[0], y: drag.to[1] }),
    );
    return;
  }
  const [left, bottom, right, top] = shapedRect(drag);
  void edits.mark("region", () => terrainRegion({ number: drag.number, left, bottom, right, top }));
}

function endCarry({ by, number }: Extract<Gesture, { does: "carry" }>): void {
  if (!by) {
    // A click on one of several chosen chooses it alone.
    if (chosen.things.length > 1) edits.choose([number]);
    return;
  }
  moveBy(by);
}

/** Moves the things chosen, as one undo step. */
function moveBy([dx, dy]: readonly [number, number]): void {
  const spots = chosen.things.map((each) => ({
    number: each.number,
    x: each.x + dx,
    y: each.y + dy,
  }));
  void edits.things(() => terrainThing.move(spots));
}

function endGizmo({ by, turn }: Extract<Gesture, { does: "gizmo" }>): void {
  if (turn !== 0) {
    // Several turn about their middle, as the gizmo showed them.
    const together = chosen.things.length > 1;
    void edits.things(() => terrainThing.turn(numbers(), degrees(turn), together));
  } else if (by[0] !== 0 || by[1] !== 0) moveBy(by);
}

function endBox({ x, y, adds }: Extract<Gesture, { does: "box" }>, event: PointerEvent): void {
  const { scene } = edits;
  if (!canvas || !scene) return;
  const [x0, y0] = pixel({ clientX: x, clientY: y });
  const [x1, y1] = pixel(event);
  const { width, height } = canvas;
  const { kinds } = mapLayers.now;
  const found =
    Math.hypot(event.clientX - x, event.clientY - y) < 4
      ? []
      : thingsInBox(scene.things, view, width, height, { x0, y0, x1, y1 }, kinds);
  edits.choose(adds ? [...new Set([...numbers(), ...found])] : found);
}

function plant(spots: Required<PlaceSpot>[]): void {
  const { kind, type, owner } = terrainTools.place;
  if (spots.length === 0) return;
  void edits.things(() => terrainPlace({ kind, typeId: type ?? "sloc", spots, owner }));
}

function onpointerup(event: PointerEvent): void {
  // The pointerup comes when the last button is let go, which is not the left one when another was pressed meanwhile
  // (Pointer Events' chorded buttons): a stroke or a gesture ends on any.
  if (edits.stroking) {
    canvas?.releasePointerCapture(event.pointerId);
    edits.finishStroke();
    return;
  }
  const ended = gesture;
  gesture = null;
  if (!ended) return;
  if (ended.does !== "press") canvas?.releasePointerCapture(event.pointerId);
  switch (ended.does) {
    case "carry":
      endCarry(ended);
      break;
    case "gizmo":
      endGizmo(ended);
      break;
    case "box":
      endBox(ended, event);
      break;
    case "plant":
      plant(ended.spots);
      break;
    case "draw":
    case "move":
    case "resize":
      endMark(ended);
      break;
    case "press":
      if (event.button === 0 && Math.hypot(event.clientX - ended.x, event.clientY - ended.y) < 4)
        pickHere(event);
      break;
  }
  rest();
}

function pickHere(event: PointerEvent): void {
  const pick = under(event);
  if (picking.kind === null) selected = pick;
  else if (pick) answer(pick);
}

/** Nothing under way: no box, no ghost of a drag, and the outline at rest. */
function rest(): void {
  gesture = null;
  held = null;
  box = null;
  showGhost();
  placeGizmo();
  if (!pasting) restBrush();
}

/** The browser took the pointer away (a cancel, or the capture lost): a stroke ends, a drag is dropped. */
function letGo(): void {
  edits.finishStroke();
  if (gesture) rest();
}

function onpointerleave(): void {
  hovered = null;
  pointed = null;
  if (editing && !edits.stroking) showBrush(null);
  if (pasting || placing) showGhost();
}

function ondblclick(event: MouseEvent): void {
  if (!choosesThings(terrainTools.group) || pasting || !free) return;
  const number = thingUnder(event);
  if (number === 0 || !numbers().includes(number)) return;
  terrainTools.dialog = "properties";
}

const objectKinds: Partial<Record<ThingKind, Kind>> = {
  Unit: "unit",
  Item: "item",
  Destructable: "destructable",
  Doodad: "doodad",
};

/** Makes the next click place more of what `thing` is. */
function placeMore(thing: PlacedThing): void {
  const owner = Math.max(thing.owner, 0);
  if (terrainTools.group !== "place") toggleGroup("place");
  terrainTools.place = { kind: thing.kind, type: thing.typeId, owner };
}

function oncontextmenu(event: MouseEvent): void {
  event.preventDefault();
  if (pasting) {
    terrainTools.pasting = false;
    return;
  }
  if (!free || !choosesThings(terrainTools.group)) return;
  const number = thingUnder(event);
  if (number > 0 && !numbers().includes(number)) edits.choose([number]);
  const thing = number > 0 ? edits.scene?.things[number - 1] : undefined;
  const none = chosen.things.length === 0;
  const objects = thing ? objectKinds[thing.kind] : undefined;
  const like = (each: PlacedThing) => each.kind === thing?.kind && each.typeId === thing.typeId;
  const ofThing: MenuItem[] = thing
    ? [
        {
          label: t("mapView.menu.properties"),
          run: () => (terrainTools.dialog = "properties"),
        },
        { label: t("mapView.menu.placeMore"), run: () => placeMore(thing) },
        {
          label: t("mapView.menu.chooseLike"),
          run: () =>
            edits.choose((edits.scene?.things ?? []).filter(like).map((each) => each.number)),
        },
        {
          label: t("mapView.menu.object"),
          disabled: !objects,
          run: () => objects && onobject(objects, thing.typeId),
        },
        { separator: true },
      ]
    : [];
  menu = {
    x: event.clientX,
    y: event.clientY,
    items: [
      ...ofThing,
      { label: t("mapView.menu.cut"), disabled: none, run: actions.cut },
      { label: t("mapView.menu.copy"), disabled: none, run: actions.copy },
      { label: t("mapView.menu.paste"), run: actions.paste },
      { separator: true },
      { label: t("mapView.menu.remove"), disabled: none, danger: true, run: actions.remove },
    ],
  };
}

/** Esc lets go of one thing at a time: the pick, the paste, the drag, then what is chosen. */
function backOut(): void {
  if (picking.kind !== null) answer(null);
  else if (terrainTools.pasting) terrainTools.pasting = false;
  else if (gesture) rest();
  else if (marking) edits.chooseMark("region", 0);
  else if (selecting && terrainTools.selects === "area") terrainTools.area = null;
  else if (choosesThings(terrainTools.group)) {
    if (chosen.things.length > 0) edits.choose([]);
    else terrainTools.place = { ...terrainTools.place, type: null };
  } else selected = null;
}

const arrows: Record<string, [number, number]> = {
  ArrowLeft: [-1, 0],
  ArrowRight: [1, 0],
  ArrowUp: [0, 1],
  ArrowDown: [0, -1],
};

/** An arrow: moves the things chosen by a grid step, the way it points on the screen; pans when there are none. */
function arrow([right, ahead]: [number, number]): void {
  if (chosen.things.length === 0 || !choosesThings(terrainTools.group)) {
    const by = view.distance * 0.1;
    move(panned(view, right * by, ahead * by));
    return;
  }
  // One at a time: a key held down waits for the last step.
  if (edits.busy) return;
  const turn = Math.round(view.yaw / (Math.PI / 2)) * (Math.PI / 2);
  const dx = Math.round(right * Math.cos(turn) + ahead * Math.sin(turn)) * 64;
  const dy = Math.round(-right * Math.sin(turn) + ahead * Math.cos(turn)) * 64;
  moveBy([dx, dy]);
}

function onkeydown(event: KeyboardEvent): void {
  if (event.key === "Escape") {
    backOut();
    return;
  }
  const way = arrows[event.key];
  if (way && !event.ctrlKey && !event.altKey) {
    event.preventDefault();
    arrow(way);
    return;
  }
  const whole = mapRect();
  if (event.code === "Home" && whole) {
    event.preventDefault();
    move(framed(view, whole.left, whole.bottom, whole.right, whole.top));
    return;
  }
  if (event.code === "NumpadDecimal") {
    event.preventDefault();
    if (chosen.things.length > 0 || terrainTools.mark) {
      frameChosen();
      return;
    }
    const at = selected ?? hovered;
    if (at) move({ ...view, x: at.x, y: at.y, distance: Math.min(view.distance, 900) });
    return;
  }
  const next = numpadView(view, event.code, event.ctrlKey);
  if (!next) return;
  event.preventDefault();
  move(next);
}

// Esc cancels pick mode from anywhere in the window, not only the canvas.
function onwindowkeydown(event: KeyboardEvent): void {
  if (event.key === "Escape" && picking.kind !== null) answer(null);
}

/** What the line at the bottom names: the things chosen, else what a click selected or the mouse is over. */
const named = $derived.by((): Pick | null => {
  const [thing] = chosen.things;
  if (thing) return choose({ thing, region: null, camera: null, point: null }, null);
  return selected ?? hovered;
});

/** A pick in words: its name, its type, its trigger name, or a point's place. */
function describe(pick: Pick): string {
  if (pick.kind === "point") {
    return t("mapView.point", {
      x: Math.round(pick.x),
      y: Math.round(pick.y),
      z: Math.round(pick.z),
    });
  }
  return [pick.name, pick.typeId, pick.ref].filter(Boolean).join(" · ");
}

/** The selected or hovered thing's owner, for the line at the bottom. */
function ownerOf(pick: Pick): string {
  if (pick.kind !== "unit" && pick.kind !== "startLocation") return "";
  const thing = edits.scene?.things.find(
    (each) => each.ref === pick.ref && each.x === pick.x && each.y === pick.y,
  );
  if (!thing) return "";
  if (thing.owner === 24) return t("app.folder.hostile");
  if (thing.owner === 27) return t("app.folder.passive");
  return t("mapView.player", { number: thing.owner + 1 });
}

/** The map's edges, once its terrain is read. */
const whole = $derived(edits.renderer ? mapRect() : null);
</script>

<svelte:window onkeydown={onwindowkeydown} />

<div class="relative h-full min-h-0 overflow-hidden rounded-ui bg-[#0d0d12]" data-testid="map-view">
  <canvas
    bind:this={canvas}
    class="block h-full w-full outline-none"
    tabindex="0"
    aria-label={t("main.map")}
    {onwheel}
    {onpointerdown}
    {onpointermove}
    {onpointerup}
    {onpointerleave}
    onpointercancel={letGo}
    onlostpointercapture={letGo}
    {onkeydown}
    {ondblclick}
    {oncontextmenu}
  ></canvas>
  {#if gizmo}
    <Gizmo shape={gizmo} {held} onpress={pressGizmo} {onwheel} {oncontextmenu} />
  {/if}
  {#if status !== "ready" || problems.length > 0 || software || edits.refused}
    <div class="pointer-events-none absolute left-3 top-3 flex max-w-md flex-col gap-1">
      {#if status === "loading"}
        <p class="rounded-ui bg-panel/90 px-2 py-1 text-muted">{t("mapView.loading")}</p>
      {:else if status === "failed"}
        <p class="rounded-ui bg-panel/90 px-2 py-1 text-warning">{t("mapView.failed", { error: failure })}</p>
      {/if}
      {#if software}
        <p class="rounded-ui bg-panel/90 px-2 py-1 text-warning">{t("mapView.software")}</p>
      {/if}
      {#if edits.refused}
        <p class="rounded-ui bg-panel/90 px-2 py-1 text-warning" data-testid="terrain-refused">{edits.refused}</p>
      {/if}
      {#each problems as problem (problem)}
        <p class="rounded-ui bg-panel/90 px-2 py-1 text-warning">{problem}</p>
      {/each}
    </div>
  {/if}
  {#if box}
    <div
      class="pointer-events-none absolute border border-accent bg-accent-background/30"
      style="left: {box.left}px; top: {box.top}px; width: {box.width}px; height: {box.height}px"
    ></div>
  {/if}
  <LayersBar />
  {#if mapLayers.minimap && whole}
    <Minimap
      map={whole}
      changes={edits.changes}
      {seen}
      draw={(size) => edits.renderer?.picture(size) ?? null}
      onlook={(x, y) => move({ ...view, x, y })}
    />
  {/if}
  {#if picking.kind !== null}
    <p
      class="pointer-events-none absolute left-1/2 top-3 -translate-x-1/2 rounded-ui border border-accent bg-panel/95 px-3 py-1 text-normal"
      data-testid="pick-banner"
    >
      {t("mapView.picking", { kind: t(kindNames[picking.kind]) })}
    </p>
  {/if}
  {#if chosen.things.length > 1}
    {@render line(t("mapView.chosen", { count: chosen.things.length }), "")}
  {:else if named}
    {@render line(describe(named), ownerOf(named))}
  {/if}
</div>
{#if menu}
  <ContextMenu x={menu.x} y={menu.y} items={menu.items} onclose={() => (menu = null)} />
{/if}

{#snippet line(text: string, owner: string)}
  <p
    class="pointer-events-none absolute bottom-3 left-3 max-w-[60%] truncate rounded-ui bg-panel/90 px-2 py-1 text-normal"
    data-testid="map-selection"
  >
    {text}{#if owner}<span class="text-muted"> · {owner}</span>{/if}
  </p>
{/snippet}
