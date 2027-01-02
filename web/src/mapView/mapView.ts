import { vec3, vec4 } from "gl-matrix";
import type {
  CameraMark,
  MapRect,
  PlacedThing,
  Reading,
  RegionMark,
  Scene,
  SceneLights,
  TerrainChanges,
  Use,
} from "../bridge/index.ts";
import {
  anchored,
  eye,
  eyeKeptIn,
  framed,
  groundSeen,
  keptIn,
  ray,
  unitsPerPixel,
  type View,
  viewProjection,
} from "./camera.ts";
import { fitToScreen, watchSize } from "./canvasSize.ts";
import { FrameRate } from "./frameRate.ts";
import { GlHost } from "./gl/host.ts";
import { readPathing } from "./gl/overlay.ts";
import { startPrograms } from "./gl/program.ts";
import { MapRenderer } from "./gl/renderer.ts";
import { groundPoint } from "./groundRay.ts";
import { allLayers, type Layers } from "./layers.ts";
import { startReaders } from "./model/modelReader.ts";
import { regionAt } from "./picking.ts";
import {
  byNumber,
  type Changed,
  heightAt,
  type Mark,
  type Outline,
  pathingAt,
  type RegionShape,
  type Shown,
  takeOver,
} from "./shown.ts";
import { steer } from "./steering.ts";
import { edgesOf, groundAt, readTerrain, type Terrain, waterAt } from "./terrain.ts";

/** What the view needs of the page it is in, and what it tells it. */
export type Host = {
  /** Reads a file of the map or the game, by its path, as the scene's graphics mode and tileset have it. */
  read<T>(
    path: string,
    scene: Pick<Scene, "mode" | "tileset">,
    use: Use<T>,
    how: Reading,
  ): Promise<T | null>;
  /** The camera moved, or the view has another size. */
  moved(): void;
  /** The map looks another way from above (`picture`): there is another, or more of it has loaded. */
  changed(): void;
  /** The graphics card is lost, so that nothing shows, or is back. */
  lost(is: boolean): void;
  /** Whether the user moves the camera as with a touchpad (steering.ts). */
  touchpad(): boolean;
  /** How fast the camera flies, in the map's units a second. */
  flySpeed(): number;
  /** The user wants it to fly this fast. */
  setFlySpeed(speed: number): void;
};

/** What is at a point of the view, each null when there is none. */
export type Under = {
  thing: PlacedThing | null;
  camera: CameraMark | null;
  /** The smallest region there. */
  region: RegionMark | null;
  /** The ground there; null off the map. */
  ground: [number, number, number] | null;
};

/** A point of the page, as a mouse event gives it. */
export type At = { clientX: number; clientY: number };

/** What draws: the graphics card, the processor in its place (slow), or nothing in a browser without WebGL2. */
export type Graphics = "card" | "software" | "none";

/** The game's own camera looks down 56 degrees from 1650 away (angle of attack 304). */
const game = { distance: 1650, yaw: 0, pitch: (56 * Math.PI) / 180, roll: 0 };
/** How near it is to what it looks at, at least: with no way between them it would look nowhere. A camera of a map can have none. */
const nearest = 1;
/** The same for all the paths that a model or a texture is asked for by. */
const fileKey = (path: string): string =>
  path
    .toLowerCase()
    .replaceAll("/", "\\")
    .replace(/\.(mdl|mdx|blp|dds|tga|tif)$/, "");

/** How near the mouse must be to a camera's cross to be on it, in the map's units there, or in pixels when that is further. */
const cameraReach = { units: 96, pixels: 12 };
/** How much nearer than a cross the ground is that hides it, so that the ground it is on does not. */
const overCross = 64;
/**
 * How many milliseconds at least are from one frame to the next while a map loads, but for one that the user waits for. To draw
 * as often as the screen shows it made it load for a third longer (measured 2026-12-26).
 */
const loadingPace = 150;
/** From how near one thing is looked at. */
const near = 900;
/** How far over the ground the camera flies at least: from there none of the ground before it is too near to be drawn. */
const overGround = 64;
/** How high over the ground it flies at most. */
const highest = 20_000;
/**
 * How far away the ground in the middle of the view is at most for the camera to go by it: so far, or from high up so many times as
 * far as the ground below it.
 */
const [anchorReach, anchorSlant] = [10_000, 3];
/** From how far it looks at a point in the air, at least and at most. */
const [airNearest, airFurthest] = [1000, 4000];
/** How far down it looks at what it is moved over after a flight, if it looked at the horizon. */
const lookDown = 0.6;

/**
 * The map as it is drawn, on a canvas of its own. It has the only copy of the scene the page keeps, and draws from that
 * whatever happens, a lost graphics context too. It has the camera, which the mouse and the keys move (steering.ts). It
 * knows nothing of the pages: they give it what the core said, and ask it what is under the mouse.
 */
export class MapView {
  readonly canvas: HTMLCanvasElement;
  readonly #host: Host;
  #gl: GlHost | null = null;
  #renderer: MapRenderer | null = null;
  #shown: Shown | null = null;
  #layers = allLayers;
  /** What there is besides a map as it is opened. */
  readonly #empty = {
    lights: null,
    hidden: new Set<number>(),
    chosen: [],
    faint: false,
    marked: [],
    drafts: [],
    ghosts: [],
    outlines: [],
  } satisfies Partial<Shown>;
  #camera: View = { x: 0, y: 0, z: 0, ...game };
  /** Whether the camera looks at a point in the air: it has flown, and there is no ground near by in the middle of the view. */
  #aloft = false;
  #limited = true;
  #locked = false;
  #map = "";
  #frame = 0;
  /** When the last frame was drawn, and whether the user waits for the next. */
  #drawn = Number.NEGATIVE_INFINITY;
  #urgent = false;
  #attached = false;
  /** Counts the frames while somebody wants to know. */
  #rate: FrameRate | null = null;
  /** Every file that it has asked for, also those that are not there. */
  readonly #asked = new Set<string>();
  #textureSide: number | null = null;
  #rests = false;

  constructor(host: Host) {
    this.#host = host;
    this.canvas = document.createElement("canvas");
    this.canvas.className = "block h-full w-full outline-none";
    this.canvas.tabIndex = 0;
    this.canvas.addEventListener("webglcontextlost", () => host.lost(true));
    this.canvas.addEventListener("webglcontextrestored", () => host.lost(false));
    steer(this.canvas, this);
  }

  /**
   * Shows the view in an element of the page, which it fills, until the function it gives is called. It keeps what it has
   * loaded meanwhile, so a page that comes back shows the map at once.
   */
  readonly attach = (holder: HTMLElement): (() => void) => {
    holder.append(this.canvas);
    const unwatch = watchSize(this.canvas, (size) => this.#fit(size));
    this.#attached = true;
    this.#rate?.restart();
    this.#fit();
    this.#redraw();
    return () => {
      unwatch();
      this.#attached = false;
      cancelAnimationFrame(this.#frame);
      this.#frame = 0;
      this.canvas.remove();
    };
  };

  /**
   * Shows a map as the core has it now. The camera starts over player 1's start location, else the map's middle, and stays
   * where it is when the map is the one it is over already. What is chosen on that one stays too, and what has been loaded
   * of it, unless it was read from disk again, or has another mode, tileset or files for its water now.
   * @param map Which map it is.
   * @param ground The scene's ground, as the core gives its bytes.
   * @param again Whether it was read from disk since it was shown last: its own files may be others.
   * @param lights What lights it at the hour to show; null for noon.
   */
  show(
    map: string,
    scene: Scene,
    ground: ArrayBuffer,
    things: readonly PlacedThing[],
    again = false,
    lights: SceneLights | null = null,
  ): void {
    const terrain = readTerrain(ground, scene.left, scene.bottom);
    const before = map === this.#map ? this.#shown : null;
    const now = { scene, terrain, things: byNumber(things), lights };
    // What the renderer takes once, when it is made.
    const looks = ({
      scene: { mode, tileset, water },
      terrain: { columns },
    }: Pick<Shown, "scene" | "terrain">) =>
      JSON.stringify([mode, tileset, columns > 0, water.texture, water.frames, water.shore]);
    const kept = before !== null && !again && looks(before) === looks(now);
    const sameSize =
      before?.terrain.columns === terrain.columns && before.terrain.rows === terrain.rows;
    const shown = kept ? before : { ...this.#empty, layers: this.#layers, ...before };
    this.#shown = Object.assign(shown, now, { pathing: sameSize ? before.pathing : null });
    if (!before) {
      this.#camera = { ...startOf(things, terrain), ...game };
      this.#aloft = false;
    }
    this.#map = map;
    if (kept) {
      this.#take({ ground: "all", cliffs: true, things: true, marks: true, pathing: true });
      this.#renderer?.update("lights");
    } else {
      // What it asked for before may be of no use now, as another mode's textures are.
      this.#asked.clear();
      this.#gl ??= new GlHost(this.canvas, this.#build);
      this.#gl.make();
    }
    this.#stay();
  }

  /**
   * How long the sides of a texture are at most, and null for as long as in its file. With another length all of the map is loaded
   * anew, as what the card has of a texture stays.
   */
  set textureSide(side: number | null) {
    if (side === this.#textureSide) return;
    this.#textureSide = side;
    this.#gl?.make();
  }

  /** Whether it has nothing of the map on the graphics card, and draws nothing, as that is too much for the card. */
  set rests(rests: boolean) {
    if (rests === this.#rests) return;
    this.#rests = rests;
    this.#gl?.make();
  }

  /** Gets ready for a map in a graphics mode while the core has yet to say what there is of it. */
  prepare(mode: Scene["mode"]): void {
    this.#gl ??= new GlHost(this.canvas, this.#build);
    const { gl } = this.#gl;
    if (!gl) return;
    // A context that is lost takes nothing: what is made once it is back has shaders made too.
    if (!gl.isContextLost()) startPrograms(gl, mode !== "sd");
    startReaders();
  }

  /** Takes over what an edit of the map changed; what it says of a whole new scene is for `show`. */
  change(changes: TerrainChanges): void {
    if (this.#shown) this.#take(takeOver(this.#shown, changes));
  }

  /**
   * Lights the map another way, with all that is loaded kept.
   * @param noon Its lights at noon, which its pictures have (`picture`).
   * @param now Its lights at the hour to show.
   */
  light(noon: SceneLights, now: SceneLights): void {
    if (!this.#shown) return;
    this.#shown.scene = { ...this.#shown.scene, lights: noon };
    this.#change("lights", now);
  }

  /** Shows these placed things in place of those it showed: their types look another way. */
  setThings(things: readonly PlacedThing[]): void {
    if (!this.#shown) return;
    this.#shown.things = byNumber(things);
    this.#take({ ground: null, cliffs: false, things: true, marks: false, pathing: false });
  }

  /** Has the things with these numbers not show, nor the mouse find them; all others do. */
  hide(numbers: ReadonlySet<number>): void {
    if (!this.#shown || (numbers.size === 0 && this.#shown.hidden.size === 0)) return;
    this.#shown.hidden = numbers;
    this.#take({ ground: null, cliffs: false, things: true, marks: false, pathing: false });
  }

  #take(changed: Changed): void {
    void this.#renderer?.take(changed, [this.#camera.x, this.#camera.y]);
  }

  /** Which map it shows, as `show` was told; "" for none. */
  get map(): string {
    return this.#map;
  }

  /** Whether what it shows can be made of a file, or would be if that were there. */
  shows(path: string): boolean {
    return this.#asked.has(fileKey(path));
  }

  /** Shows nothing. */
  clear(): void {
    this.#asked.clear();
    if (!this.#map) return;
    this.#map = "";
    this.#shown = null;
    this.#gl?.clear();
    const gl = this.#gl?.gl;
    gl?.clearColor(0, 0, 0, 0);
    gl?.clear(gl.COLOR_BUFFER_BIT);
  }

  /** What draws it; the card until a map has been shown. */
  get graphics(): Graphics {
    if (!this.#gl) return "card";
    const { gl } = this.#gl;
    if (!gl) return "none";
    const info = gl.getExtension("WEBGL_debug_renderer_info");
    const name = gl.getParameter(info ? info.UNMASKED_RENDERER_WEBGL : gl.RENDERER);
    return /swiftshader|basic render|llvmpipe|software/i.test(String(name)) ? "software" : "card";
  }

  /** What it shows of the map, whatever map that is. */
  get layers(): Layers {
    return this.#layers;
  }

  set layers(layers: Layers) {
    this.#layers = layers;
    this.#change("layers", layers);
  }

  /** Gives it the pathing to paint, as the core gives its bytes. */
  setPathing(bytes: ArrayBuffer): void {
    this.#change("pathing", readPathing(bytes));
  }

  /** The scene it shows, with what edits have changed; null for none. */
  get scene(): Scene | null {
    return this.#shown?.scene ?? null;
  }

  /** The placed things by their numbers, with what edits have changed. */
  get things(): ReadonlyMap<number, PlacedThing> {
    return this.#shown?.things ?? new Map();
  }

  /** Draws the game's selection circle around each of the things with these numbers, or a faint one. */
  choose(numbers: readonly number[], faint = false): void {
    this.#change("faint", faint);
    this.#change("chosen", numbers);
  }

  /** Has these regions and cameras stand out from the others. */
  mark(marks: readonly Mark[]): void {
    this.#change("marked", marks);
  }

  /** Draws things half see-through that are not on the map, as they would stand there. */
  showGhosts(things: readonly PlacedThing[]): void {
    this.#change("ghosts", things);
  }

  /** Draws regions as they would be, each in place of the one on the map with its number, all as those that stand out. */
  draft(regions: readonly RegionShape[]): void {
    this.#change("drafts", regions);
  }

  /** Draws white lines on the ground. */
  outline(outlines: readonly Outline[]): void {
    this.#change("outlines", outlines);
  }

  /** Where the camera is and looks. */
  get camera(): View {
    return this.#camera;
  }

  /** Whether it looks at a point in the air, and not at the ground. */
  get aloft(): boolean {
    return this.#aloft;
  }

  /** How high over the ground the point is that it looks at: also after an edit has raised or lowered that, until the next move. */
  get over(): number {
    const { x, y, z } = this.#camera;
    return this.#shown ? z - this.groundAt(x, y) : 0;
  }

  /**
   * Moves the camera, as far as it may go, and while it is locked at the game camera's distance and angles. It looks at the
   * ground, whatever height it is asked to look at.
   */
  move(to: View): void {
    this.look(this.#locked ? { ...to, ...game } : to);
  }

  /**
   * The same for one look from elsewhere, such as through a camera of the map: a lock counts again with the next move.
   * @param over How high over the ground the point is that it looks at.
   */
  look(to: View, over = 0): void {
    const kept = this.#kept(to.distance >= nearest ? to : { ...to, distance: nearest });
    this.#aloft = over !== 0;
    this.#goTo(this.#shown ? { ...kept, z: this.groundAt(kept.x, kept.y) + over } : kept);
  }

  /** Has the camera look at the ground as it is now, and within the bounds that count now. One in the air stays where it is. */
  #stay(): void {
    if (this.#aloft) this.#goTo(this.#camera);
    else this.look(this.#camera);
  }

  /** Gives what brings the camera back to how it is now, unless the view shows another map by then. */
  remember(): () => void {
    const [map, camera, aloft] = [this.#map, this.#camera, this.#aloft];
    return () => {
      if (this.#map !== map) return;
      this.#camera = camera;
      this.#aloft = aloft;
      this.#stay();
    };
  }

  /**
   * Moves the camera, whatever it looks at then, but over the ground. The next move goes by the ground in the middle of the view,
   * and where there is none by a point in the air.
   */
  fly(to: View): void {
    const terrain = this.#shown?.terrain;
    if (!terrain) return;
    const { bounds } = this;
    const flown = bounds ? eyeKeptIn(to, this.#camera, bounds) : to;
    const [x = 0, y = 0, z = 0] = eye(flown);
    const ground = groundAt(terrain, x, y);
    // Home can have put it higher than it flies.
    const top = Math.max(ground + highest, this.eye[2]);
    const height = Math.min(Math.max(z, ground + overGround), top);
    const over = { ...flown, z: flown.z + height - z };
    const forward = vec3.subtract(vec3.create(), [over.x, over.y, over.z], eye(over));
    const point = groundPoint(terrain, eye(over), vec3.normalize(forward, forward));
    const hit = point && anchored(over, point);
    const reach = Math.max(anchorReach, (height - ground) * anchorSlant);
    // Where a pan would not let it look, it does not hold on to the ground either.
    this.#aloft = !hit || hit.distance > reach || this.#kept(hit) !== hit;
    if (hit && !this.#aloft) this.#goTo(hit);
    else {
      // No further than the ground, or that would be too near to be drawn.
      const distance = Math.min(
        Math.max(over.distance, airNearest),
        airFurthest,
        hit?.distance ?? Infinity,
      );
      const from = eye(over);
      const [ahead = 0, aside = 0, up = 0] = forward;
      this.#goTo({
        ...over,
        x: (from[0] ?? 0) + ahead * distance,
        y: (from[1] ?? 0) + aside * distance,
        z: (from[2] ?? 0) + up * distance,
        distance,
      });
    }
  }

  #goTo(view: View): void {
    this.#camera = view;
    this.#urgent = true;
    this.#host.moved();
    this.#redraw();
  }

  /** Gives the camera the game's distance and angles, where it is. */
  snap(): void {
    this.move({ ...this.#camera, ...game });
  }

  /**
   * Whether the camera goes no further than a bit outside the map's camera bounds, as it does until that is switched off
   * (mdlsvensson, 2026-12-25).
   */
  set limited(limited: boolean) {
    if (limited === this.#limited) return;
    this.#limited = limited;
    this.#stay();
  }

  /** Whether the camera stays at the game camera's distance and angles, and only goes over the ground. */
  get locked(): boolean {
    return this.#locked;
  }

  set locked(locked: boolean) {
    if (locked === this.#locked) return;
    this.#locked = locked;
    if (locked) this.move(this.#camera);
  }

  /** Moves the camera over a rectangle of the map, far enough away to see all of it, but no nearer than it needs to be. */
  frame(rect: MapRect): void {
    const from = this.#lookingDown;
    // Where the camera can look, with as much around it as shows what lies further out.
    const { x, y } = this.#kept(framed(from, rect, this.#aspect));
    const across = Math.max(x - rect.left, rect.right - x);
    const up = Math.max(y - rect.bottom, rect.top - y);
    const around = { left: x - across, bottom: y - up, right: x + across, top: y + up };
    const to = framed(from, around, this.#aspect);
    this.move({ ...to, distance: Math.max(to.distance, Math.min(from.distance, near)) });
  }

  /** Moves the camera over a point of the map, from as far away as it is. */
  moveOver(x: number, y: number): void {
    this.move({ ...this.#lookingDown, x, y });
  }

  /** The camera as it goes elsewhere: from the horizon, or from below, it would not see what lies on the ground. */
  get #lookingDown(): View {
    const { pitch } = this.#camera;
    if (!this.#aloft && pitch >= 0) return this.#camera;
    return { ...this.#camera, pitch: Math.max(pitch, lookDown) };
  }

  /** How many times as wide as high the view is. */
  get #aspect(): number {
    return Math.max(this.canvas.width, 1) / Math.max(this.canvas.height, 1);
  }

  /** Moves the camera so far from the map that all of it shows. */
  frameMap(): void {
    if (this.edges) this.move(framed(this.#lookingDown, this.edges, this.#aspect));
  }

  /** A view of the map as the camera may have it: itself when it may. */
  #kept(view: View): View {
    const { bounds } = this;
    const kept = bounds ? keptIn(view, bounds) : view;
    return kept.x === view.x && kept.y === view.y ? view : kept;
  }

  /**
   * What the camera is kept in; null for nothing. The map's edges are the bounds of one whose info file has none, or none with
   * room.
   */
  get bounds(): MapRect | null {
    if (!this.#limited) return null;
    const camera = this.#shown?.scene.bounds?.camera;
    const hasRoom = camera && camera.left < camera.right && camera.bottom < camera.top;
    return hasRoom ? camera : this.edges;
  }

  /** The middle of the things chosen, or of the regions and cameras, which the camera turns round; null while there are none. */
  get pivot(): [x: number, y: number, z: number] | null {
    const shown = this.#shown;
    if (!shown) return null;
    const { chosen, marked, scene, things } = shown;
    const middles = [
      ...chosen.flatMap((number) => {
        const thing = things.get(number);
        return thing ? [this.middleOf(thing)] : [];
      }),
      ...marked.flatMap((mark) => this.#cornersOf(mark, scene)),
    ];
    if (middles.length === 0) return null;
    const middle = (axis: 0 | 1 | 2) => {
      const all = middles.map((each) => each[axis]);
      const least = all.reduce((a, b) => Math.min(a, b), Infinity);
      return (least + all.reduce((a, b) => Math.max(a, b), -Infinity)) / 2;
    };
    return [middle(0), middle(1), middle(2)];
  }

  /** The corners of a region, as high as its middle, or a camera's cross. */
  #cornersOf({ kind, number }: Mark, { cameras, regions }: Scene): [number, number, number][] {
    if (kind === "camera") {
      return cameras.filter((each) => each.number === number).map((each) => this.crossOf(each));
    }
    const region = regions.find((each) => each.number === number);
    if (!region) return [];
    const { left, bottom, right, top } = region;
    const height = this.surfaceAt((left + right) / 2, (bottom + top) / 2);
    return [
      [left, bottom, height],
      [right, top, height],
    ];
  }

  /** How many of the map's units a pixel of the page is at a point of the map, else where the camera looks; none behind it. */
  unitsPerPixel(point?: readonly [x: number, y: number, z: number]): number {
    return unitsPerPixel(this.#camera, this.canvas.clientHeight, point);
  }

  /** The map's edges; null while there is none. */
  get edges(): MapRect | null {
    return this.#shown && edgesOf(this.#shown.terrain);
  }

  get touchpad(): boolean {
    return this.#host.touchpad();
  }

  get flySpeed(): number {
    return this.#host.flySpeed();
  }

  set flySpeed(speed: number) {
    this.#host.setFlySpeed(speed);
  }

  /** What is at a point of the page; null while nothing is drawn. */
  under(at: At): Under | null {
    const { canvas } = this;
    if (!this.#shown || !this.#renderer) return null;
    const { scene, things, layers } = this.#shown;
    const [px, py] = this.#pixel(at);
    const number = this.#renderer.pickAt(this.#camera, canvas.width, canvas.height, px, py);
    const ground = this.groundUnder(at);
    const surface = this.surfaceUnder(at);
    return {
      thing: things.get(number) ?? null,
      camera: this.cameraUnder(at),
      region: surface && layers.regions ? regionAt(scene.regions, surface[0], surface[1]) : null,
      ground,
    };
  }

  /**
   * The camera whose cross is nearest to a point of the page, among those that show there and lie within so many of the map's units,
   * or so many pixels; null for none.
   */
  cameraUnder(
    at: At,
    { units, pixels }: { units: number; pixels: number } = cameraReach,
  ): CameraMark | null {
    if (!this.#shown?.layers.cameras) return null;
    const { left, top } = this.canvas.getBoundingClientRect();
    const place = this.onCanvas();
    let best: CameraMark | null = null;
    let nearest = Number.POSITIVE_INFINITY;
    for (const camera of this.#shown.scene.cameras) {
      const cross = this.crossOf(camera);
      const [x, y] = place(...cross) ?? [];
      if (x === undefined || y === undefined) continue;
      const away = Math.hypot(x - (at.clientX - left), y - (at.clientY - top));
      const reach = Math.max(units / this.unitsPerPixel(cross), pixels);
      if (away > reach || away >= nearest || this.#isHidden(camera)) continue;
      best = camera;
      nearest = away;
    }
    return best;
  }

  /** Whether the ground lies before a camera's cross, or for one below the ground before the place over it. */
  #isHidden({ x, y, z }: CameraMark): boolean {
    if (!this.#shown) return true;
    const from = eye(this.#camera);
    const to = vec3.fromValues(x, y, this.groundAt(x, y) + Math.max(z, 0));
    const way = vec3.subtract(vec3.create(), to, from);
    const before = groundPoint(this.#shown.terrain, from, vec3.normalize(way, way));
    return before !== null && vec3.distance(from, before) < vec3.distance(from, to) - overCross;
  }

  /** Where the cross of a camera is: over the point of the ground that it looks at, by its height. */
  crossOf({ x, y, z }: Pick<CameraMark, "x" | "y" | "z">): [x: number, y: number, z: number] {
    return [x, y, this.groundAt(x, y) + z];
  }

  /** The point of the ground at a point of the page; null off the map, and while there is none. */
  groundUnder(at: At): [x: number, y: number, z: number] | null {
    if (!this.#shown) return null;
    const { origin, direction } = this.ray(at);
    return groundPoint(this.#shown.terrain, origin, direction);
  }

  /** The same of what shows: the ground, or the water over it where that shows. */
  surfaceUnder(at: At): [x: number, y: number, z: number] | null {
    const shown = this.#shown;
    if (!shown) return null;
    const { origin, direction } = this.ray(at);
    return groundPoint(shown.terrain, origin, direction, (x, y) => heightAt(shown, x, y));
  }

  /** The line of sight through a point of the page. */
  ray(at: At): { origin: vec3; direction: vec3 } {
    const { width, height } = this.canvas;
    return ray(this.#camera, width, height, ...this.#pixel(at));
  }

  /** How high the ground is at a point of the map. */
  groundAt(x: number, y: number): number {
    return this.#shown ? groundAt(this.#shown.terrain, x, y) : 0;
  }

  /** How high the water over the ground is at a point, whether it shows or not; null where there is none. */
  waterAt(x: number, y: number): number | null {
    return this.#shown && waterAt(this.#shown.terrain, x, y);
  }

  /** The pathing's cell at a point; null off the map, and while the pathing is not there (`setPathing`). */
  pathingAt(x: number, y: number): number | null {
    return this.#shown && pathingAt(this.#shown, x, y);
  }

  /** How high the ground is at a point of the map, or the water over it where that shows. */
  surfaceAt(x: number, y: number): number {
    return this.#shown ? heightAt(this.#shown, x, y) : 0;
  }

  /** Where the camera is. */
  get eye(): [x: number, y: number, z: number] {
    const [x = 0, y = 0, z = 0] = eye(this.#camera);
    return [x, y, z];
  }

  /** Where the middle of a thing's body is; the thing's place while that is not known (see the renderer's). */
  middleOf(thing: PlacedThing): [x: number, y: number, z: number] {
    return this.#renderer?.middleOf(thing) ?? [thing.x, thing.y, thing.z];
  }

  /** Gives, for the camera as it is now, where points of the map are on the canvas in the page's pixels; null behind it. */
  onCanvas(): (x: number, y: number, z: number) => [number, number] | null {
    const { width, height, clientWidth, clientHeight } = this.canvas;
    const matrix = viewProjection(this.#camera, width, height);
    return (x, y, z) => {
      const [across = 0, up = 0, , far = 0] = vec4.transformMat4(
        [0, 0, 0, 0],
        [x, y, z, 1],
        matrix,
      );
      if (far <= 0) return null;
      return [((across / far + 1) / 2) * clientWidth, ((1 - up / far) / 2) * clientHeight];
    };
  }

  // The canvas's own pixel at a point of the page.
  #pixel({ clientX, clientY }: At): [number, number] {
    const box = this.canvas.getBoundingClientRect();
    const scale = this.canvas.width / Math.max(box.width, 1);
    return [(clientX - box.left) * scale, (clientY - box.top) * scale];
  }

  /** The points of the ground at the view's corners, from the top left round. */
  get seen(): [number, number][] {
    const { width, height } = this.canvas;
    const [x, y] = this.eye;
    return groundSeen(this.#camera, width, height, this.#aloft ? this.groundAt(x, y) : undefined);
  }

  /** Ends once all textures and models are there of what it was asked to show so far; at once while nothing is drawn. */
  async allLoaded(): Promise<void> {
    let renderer: MapRenderer | null;
    do {
      renderer = this.#renderer;
      await renderer?.allLoaded();
      // Another took its place when all of the map was loaded anew.
    } while (renderer !== this.#renderer);
  }

  /**
   * The whole map from above, `size` by `size` pixels (see `onPicture`), with what has loaded of it so far (`allLoaded`); null while
   * nothing is drawn, and for no pixels.
   */
  async picture(size: number): Promise<ImageData | null> {
    if (size < 1) return null;
    return this.#renderer?.picture(size) ?? null;
  }

  readonly #build = (gl: WebGL2RenderingContext): (() => void) => {
    const shown = this.#shown;
    // A map without terrain has nothing to stand on.
    if (this.#rests || !shown || shown.terrain.columns === 0) return () => {};
    const gone = new AbortController();
    const renderer = new MapRenderer(
      gl,
      shown,
      {
        read: (path, use, { classic, side, later } = {}) => {
          this.#asked.add(fileKey(path));
          const scene = classic ? { ...shown.scene, mode: "sd" as const } : shown.scene;
          // What is left for later is the rest of a texture (textureFile.ts).
          const most = later ? (this.#textureSide ?? undefined) : side;
          const how = { side: most, later, signal: gone.signal };
          return this.#host.read(path, scene, use, how);
        },
        redraw: this.#redraw,
        changed: this.#host.changed,
      },
      [this.#camera.x, this.#camera.y],
    );
    this.#renderer = renderer;
    this.#redraw();
    return () => {
      this.#renderer = null;
      gone.abort();
      renderer.dispose();
    };
  };

  #change<Part extends Parameters<MapRenderer["update"]>[0]>(part: Part, to: Shown[Part]): void {
    if (!this.#shown || this.#shown[part] === to) return;
    this.#shown[part] = to;
    this.#renderer?.update(part);
  }

  /** Hears twice a second how many frames a second are drawn, and has the view draw all the time; null for no more of it. */
  set heard(tell: ((rate: number) => void) | null) {
    this.#rate = tell && new FrameRate(tell);
    this.#redraw();
  }

  #fit(size?: ResizeObserverSize): void {
    if (!fitToScreen(this.canvas, size)) return;
    this.#host.moved();
    // At once: another size has emptied the canvas.
    this.#draw(performance.now());
  }

  readonly #redraw = (): void => {
    if (this.#frame || !this.#attached) return;
    this.#frame = requestAnimationFrame((now) => {
      this.#frame = 0;
      // The card has enough to do with what loads.
      const waits = this.#renderer?.loading && !this.#urgent;
      if (waits && now - this.#drawn < loadingPace) {
        this.#redraw();
        return;
      }
      this.#draw(now);
      // Animations and water keep it drawing, a frame at a time.
      if (this.#renderer?.moving || this.#rate) this.#redraw();
    });
  };

  #draw(now: number): void {
    this.#drawn = now;
    this.#urgent = false;
    this.#renderer?.draw(this.#camera, this.canvas.width, this.canvas.height, now);
    this.#rate?.drew(now);
  }
}

/** Where the camera starts over a map. */
function startOf(
  things: readonly PlacedThing[],
  terrain: Terrain,
): { x: number; y: number; z: number } {
  const home = things.find(({ kind, player }) => kind === "startLocation" && player === 0);
  const { left, bottom, right, top } = edgesOf(terrain);
  const x = home?.x ?? (left + right) / 2;
  const y = home?.y ?? (bottom + top) / 2;
  return { x, y, z: groundAt(terrain, x, y) };
}
