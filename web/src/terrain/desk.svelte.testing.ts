/** For the terrain's tests: the editor over a core with a small flat map, and a mouse whose place on the page is that on the map. */
import { render, screen, within } from "@testing-library/svelte";
import { flushSync } from "svelte";
import { expect, vi } from "vitest";
import {
  type CameraMark,
  connect,
  type Kind,
  type MapInfo,
  type MapState,
  on,
  type PlacedThing,
  type RegionMark,
  type Scene,
  type TerrainChanges,
  type TreeEntry,
  type Use,
} from "../bridge/index.ts";
import { answered, FakeCore, idOf, mapAt, tableOf } from "../bridge/testing.ts";
import type { OpenMap, Shell } from "../controls/index.ts";
import { ObjectLists } from "../lists/index.ts";
import { cameraMark, footman, regionMark, terrainBytes } from "../mapView/testing.ts";
import TerrainContents from "./contents/TerrainContents.svelte";
import TerrainInspector from "./inspector/TerrainInspector.svelte";
import { sharedBy } from "./inspector/testing.ts";
import TerrainShelf from "./shelf/TerrainShelf.svelte";
import TerrainStage from "./TerrainStage.svelte";
import TerrainToolbar from "./TerrainToolbar.svelte";
import { TerrainEditor } from "./terrain.svelte.ts";

type Answer = ReturnType<typeof answered>;

/** What is on the map, and what the core answers besides. */
export type Given = {
  things?: PlacedThing[];
  regions?: RegionMark[];
  cameras?: CameraMark[];
  /** What else the scene has. */
  scene?: Partial<Scene>;
  /** The objects of some kinds. */
  objects?: Partial<Record<Kind, TreeEntry[]>>;
  /** The answers to some messages, by their names. */
  answers?: Record<string, (args: never) => Answer>;
};

/** What the core says when nothing has changed. */
const unchanged = {
  scene: null,
  ground: null,
  cliffs: null,
  pathing: null,
  things: [],
  gone: [],
  regions: null,
  cameras: null,
} satisfies Omit<TerrainChanges, "number">;

/** 17 by 17 corners around 0, 0. */
const side = { columns: 17, rows: 17, left: -1024, bottom: -1024 };

const reads = [
  "scene",
  "things",
  "changes",
  "palette",
  "players",
  "placeType",
  "weathers",
  "sounds",
  "tileset",
  "tables",
  "properties",
  "lights",
];

/** The editor with a map open that shows. `stop` is to be called at the end. */
export async function openTerrain(given: Given = {}) {
  const { things = [footman()], regions = [regionMark()], cameras = [cameraMark()] } = given;
  const scene = {
    mode: "de",
    number: 0,
    ground: 1,
    ...side,
    tileset: "L",
    tilesetName: "Lordaeron Summer",
    textures: [],
    cliffs: [],
    water: {},
    regions,
    cameras,
    problems: [],
    ...given.scene,
  } as unknown as Scene;
  let version = 1;
  let lit = 1;
  let imported = 1;
  let changes: Partial<TerrainChanges> = {};
  const parts = () => ({
    terrain: { version, changes: 0 },
    objects: { version: 1, changes: 0 },
    light: { version: lit, changes: 0 },
    imports: { version: imported, changes: 0 },
  });
  const state = (): MapState => ({
    dirty: true,
    canUndo: true,
    canRedo: false,
    title: null,
    options: null,
    parts: parts(),
  });

  const answers: Record<string, (args: never) => Answer> = {
    "terrain.scene": () => answered({ ...scene, number: version }),
    "terrain.things": () => answered(tableOf(things)),
    "terrain.changes": () => answered({ ...unchanged, ...changes, number: version }),
    "terrain.palette": () => answered({ tiles: [], cliffs: [] }),
    "terrain.players": () => answered([{ number: 0, name: "Player 1" }]),
    "terrain.weathers": () => answered([]),
    "terrain.sounds": () => answered([]),
    "terrain.lights": () => answered({ sky: "", waterSky: "" }),
    "terrain.tables": () => answered({ items: [], groups: [] }),
    "terrain.properties": ({ numbers }: { numbers: number[] }) =>
      answered(sharedBy(things.filter(({ number }) => numbers.includes(number)))),
    "objects.tree": ({ kind }: { kind: Kind }) => answered(given.objects?.[kind] ?? []),
    ...given.answers,
  };
  const core = new FakeCore(({ command, args }) =>
    (answers[command] ?? (() => answered()))(args as never),
  );
  const ground = new Uint8Array(terrainBytes(side.columns, side.rows, () => 0));
  core.read = async <T>(address: string, use: Use<T>) => {
    const isThings = address.startsWith("/terrain/things");
    return use(
      isThings ? new TextEncoder().encode(JSON.stringify(tableOf(things))) : ground.slice(),
    );
  };
  vi.spyOn(core, "read");
  connect(core);

  const open = new Opened({ ...mapAt("C:\\Maps\\Sample") }, state());
  on("map", "changed", (told) => {
    open.state = told;
  });
  const said: string[] = [];
  const shown: [Kind, string][] = [];
  const shell: Shell = {
    get map() {
      return open.map;
    },
    opening: false,
    problems: [],
    warnings: [],
    facts: [{ name: "Name", value: "Sample" }],
    beforeSave: async () => {},
    openMap: async () => {},
    say: (text) => said.push(text),
    keyOf: () => "",
    hasKey: () => false,
    visit: () => {},
    show: () => {},
    showSettings: () => {},
    shows: () => true,
    unfold: () => {},
    showObject: (kind, id) => shown.push([kind, id]),
    showSound: null,
    usedBy: null,
    mapBeside: null,
    importer: null,
  };
  const editor = new TerrainEditor(shell);
  const { view } = editor;
  const under = { number: 0 };
  view.groundUnder = ({ clientX, clientY }) => [clientX, clientY, 0];
  view.surfaceUnder = (at) => view.groundUnder(at);
  view.cameraUnder = (at, { units, pixels } = { units: 96, pixels: 12 }) => {
    const [x, y] = view.groundUnder(at) ?? [Number.NaN, Number.NaN];
    const reach = Math.max(units, pixels * view.unitsPerPixel());
    const cameras = view.layers.cameras ? (view.scene?.cameras ?? []) : [];
    return cameras.find((camera) => Math.hypot(camera.x - x, camera.y - y) <= reach) ?? null;
  };
  view.under = ({ clientX, clientY }) => ({
    thing: view.things.get(under.number) ?? null,
    camera: null,
    region: null,
    ground: [clientX, clientY, 0],
  });
  view.canvas.setPointerCapture = () => {};
  const stop = $effect.root(() => editor.follow());
  await vi.waitFor(() => expect(editor.drawn.ready).toBe(true));
  flushSync();

  const event = (x: number, y: number, more: Partial<PointerEvent> = {}) =>
    ({
      button: 0,
      pointerId: 1,
      clientX: x,
      clientY: y,
      shiftKey: false,
      ctrlKey: false,
      ...more,
    }) as PointerEvent;
  const { mouse } = editor;

  const desk = {
    editor,
    lists: new ObjectLists(shell),
    shell,
    said,
    /** The objects gone to on the page that shows them. */
    shown,
    /** The number of the thing under the mouse; 0 for none. */
    under,
    /** The edits sent, each with the part of the message's name after the dot. */
    get sent(): [string, unknown][] {
      return core.asked
        .filter(({ command }) => command.startsWith("terrain."))
        .map(({ command, args }): [string, unknown] => [command.replace("terrain.", ""), args])
        .filter(([name]) => !reads.includes(name));
    },
    core,
    press: (x: number, y: number, more?: Partial<PointerEvent>) => mouse.down(event(x, y, more)),
    move: (x: number, y: number) => {
      mouse.moved(event(x, y));
      flushSync();
    },
    release: (x: number, y: number) => mouse.up(event(x, y)),
    /** Turns the wheel away from the user, or towards them below 0. Gives whether that was for the tool in hand. */
    wheel: (notches: number, more: Partial<WheelEvent> = {}) => {
      const turned = new WheelEvent("wheel", { deltaY: -100 * notches, cancelable: true, ...more });
      mouse.wheel(turned);
      return turned.defaultPrevented;
    },
    /** Moves the mouse over a thing, or over none for 0, and waits until the page has seen what is there. */
    hover: async (number: number) => {
      under.number = number;
      mouse.moved(event(0, 0));
      await new Promise((resolve) => requestAnimationFrame(resolve));
      flushSync();
    },
    /** The core tells of an edit, and answers what it changed. */
    changed: async (more: Partial<TerrainChanges>) => {
      changes = more;
      version++;
      core.tell({ event: "map.changed", payload: state() });
      await editor.drawn.caughtUp();
      flushSync();
    },
    /** The core tells that a light of the map's is another, before it answers the edit. */
    relit: () => {
      lit++;
      core.tell({ event: "map.changed", payload: state() });
      flushSync();
    },
    /** The core tells that the map's imported files are others. */
    imported: () => {
      imported++;
      core.tell({ event: "map.changed", payload: state() });
      flushSync();
    },
    /** Another map is open. */
    openAnother: () => {
      open.info = mapAt("C:\\Maps\\Other");
      flushSync();
    },
    stop,
  };
  return desk;
}

export type Desk = Awaited<ReturnType<typeof openTerrain>>;

/** The open map as the shell has it. */
class Opened {
  info = $state.raw<MapInfo>();
  state = $state.raw<MapState>();
  readonly map: OpenMap | null = $derived(
    this.info && this.state
      ? { id: idOf(this.info.path), info: this.info, state: this.state }
      : null,
  );

  constructor(info: MapInfo, state: MapState) {
    this.info = info;
    this.state = state;
  }
}

/** Shows the areas of the page over a desk. */
export function showAreas({ editor, lists, shell }: Desk): void {
  render(TerrainToolbar, { editor, shell });
  render(TerrainContents, { editor, lists, shell });
  render(TerrainStage, { editor, lists, shell });
  render(TerrainShelf, { editor, lists });
  render(TerrainInspector, { editor, lists, shell });
}

/** An area of the page, by its name for screen readers. */
export const areas = {
  contents: () => within(screen.getByRole("complementary", { name: "Map contents" })),
  shelf: () => within(screen.getByRole("region", { name: / options$/ })),
  inspector: () => within(screen.getByRole("complementary", { name: "Selection" })),
};
