import { type vec3, vec4 } from "gl-matrix";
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
import { eye, framed, keptIn, ray, unitsPerPixel, type View, viewProjection } from "./camera.ts";
import { GlHost } from "./gl/host.ts";
import { readPathing } from "./gl/overlay.ts";
import { startPrograms } from "./gl/program.ts";
import { MapRenderer } from "./gl/renderer.ts";
import { groundPoint } from "./groundRay.ts";
import { allLayers, type Layers } from "./layers.ts";
import { startReaders } from "./model/modelReader.ts";
import { cameraAt, regionAt } from "./picking.ts";
import {
  byNumber,
  type Changed,
  heightAt,
  type Mark,
  type Outline,
  type RegionShape,
  type Shown,
  takeOver,
} from "./shown.ts";
import { steer } from "./steering.ts";
import { edgesOf, groundAt, readTerrain, type Terrain } from "./terrain.ts";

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
  /** Whether the user moves the camera as with a touchpad (steering.ts). */
  touchpad(): boolean;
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

/** How the camera may move. */
export type CameraWays = {
  /** No further than a bit outside the map's camera bounds. */
  limited: boolean;
  /** Only over the map, with the game's distance and angles. */
  locked: boolean;
};

/** The game's own camera looks down 56 degrees from 1650 away (angle of attack 304). */
const game = { distance: 1650, yaw: 0, pitch: (56 * Math.PI) / 180 };
/** The same for all the paths that a model or a texture is asked for by. */
const fileKey = (path: string): string =>
  path
    .toLowerCase()
    .replaceAll("/", "\\")
    .replace(/\.(mdl|mdx|blp|dds|tga|tif)$/, "");

/** How near the mouse must be to a camera's target to be on it, in world units. */
const cameraReach = 96;
/**
 * How many milliseconds at least are from one frame to the next while a map loads, but for one that the user waits for. To draw
 * as often as the screen shows it made it load for a third longer (measured 2026-12-26).
 */
const loadingPace = 150;
/** From how near one thing is looked at. */
const near = 900;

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
    chosen: [],
    faint: false,
    marked: [],
    drafts: [],
    ghosts: [],
    outlines: [],
  } satisfies Partial<Shown>;
  #camera: View = { x: 0, y: 0, z: 0, ...game };
  #ways: CameraWays = { limited: true, locked: false };
  #map = "";
  #frame = 0;
  /** When the last frame was drawn, and whether the user waits for the next. */
  #drawn = Number.NEGATIVE_INFINITY;
  #urgent = false;
  #attached = false;
  /** Every file that it has asked for, also those that are not there. */
  readonly #asked = new Set<string>();

  constructor(host: Host) {
    this.#host = host;
    this.canvas = document.createElement("canvas");
    this.canvas.className = "block h-full w-full outline-none";
    this.canvas.tabIndex = 0;
    steer(this.canvas, this);
  }

  /**
   * Shows the view in an element of the page, which it fills, until the function it gives is called. It keeps what it has
   * loaded meanwhile, so a page that comes back shows the map at once.
   */
  readonly attach = (holder: HTMLElement): (() => void) => {
    const sized = new ResizeObserver(() => this.#fit());
    holder.append(this.canvas);
    // Its size in the screen's pixels: on a screen of another scale nothing else is another.
    sized.observe(this.canvas, { box: "device-pixel-content-box" });
    this.#attached = true;
    this.#fit();
    this.#redraw();
    return () => {
      sized.disconnect();
      this.#attached = false;
      cancelAnimationFrame(this.#frame);
      this.#frame = 0;
      this.canvas.remove();
    };
  };

  /**
   * Shows a map as the core has it now. The camera starts over player 1's start location, else the map's middle, and stays
   * where it is when the map is the one it is over already. What is chosen on that one stays too, and what has been loaded
   * of it, unless it was read from disk again, or has another mode, tileset or water now.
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
    }: Pick<Shown, "scene" | "terrain">) => JSON.stringify([mode, tileset, columns > 0, water]);
    const kept = before !== null && !again && looks(before) === looks(now);
    const sameSize =
      before?.terrain.columns === terrain.columns && before.terrain.rows === terrain.rows;
    const shown = kept ? before : { ...this.#empty, layers: this.#layers, ...before };
    this.#shown = Object.assign(shown, now, { pathing: sameSize ? before.pathing : null });
    if (!before) this.#camera = { ...startOf(things, terrain), ...game };
    this.#map = map;
    if (kept) {
      this.#take({ ground: "all", cliffs: true, things: true, marks: true, pathing: true });
      this.#renderer?.update("lights");
    } else {
      this.#gl ??= new GlHost(this.canvas, this.#build);
      this.#gl.make();
    }
    this.move(this.#camera);
  }

  /** Gets ready for a map in a graphics mode while the core has yet to say what there is of it. */
  prepare(mode: Scene["mode"]): void {
    this.#gl ??= new GlHost(this.canvas, this.#build);
    const { gl } = this.#gl;
    if (!gl) return;
    startPrograms(gl, mode !== "sd");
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

  /**
   * Moves the camera, as its ways let it. It looks at the ground, whatever height it is asked to look at.
   */
  move(to: View): void {
    const terrain = this.#shown?.terrain;
    const kept = this.#kept(this.#ways.locked ? { ...to, ...game } : to);
    this.#camera = terrain ? { ...kept, z: groundAt(terrain, kept.x, kept.y) } : kept;
    this.#urgent = true;
    this.#host.moved();
    this.#redraw();
  }

  /** Gives the camera the game's distance and angles, where it is. */
  snap(): void {
    this.move({ ...this.#camera, ...game });
  }

  /**
   * How the camera may move. It goes no further than a bit outside the map's camera bounds, until that is switched off
   * (mdlsvensson, 2026-12-25).
   */
  set ways(ways: CameraWays) {
    this.#ways = ways;
    this.move(this.#camera);
  }

  /** Moves the camera over a rectangle of the map, far enough away to see all of it, but no nearer than it needs to be. */
  frame(rect: MapRect): void {
    // Where the camera can look, with as much around it as shows what lies further out.
    const { x, y } = this.#kept(framed(this.#camera, rect));
    const across = Math.max(x - rect.left, rect.right - x);
    const up = Math.max(y - rect.bottom, rect.top - y);
    const around = { left: x - across, bottom: y - up, right: x + across, top: y + up };
    const to = framed(this.#camera, around);
    this.move({ ...to, distance: Math.max(to.distance, Math.min(this.#camera.distance, near)) });
  }

  /** A view of the map as the camera may have it. Its edges are the bounds of a map whose info file has none, or none with room. */
  #kept(view: View): View {
    if (!this.#ways.limited) return view;
    const camera = this.#shown?.scene.bounds?.camera;
    const hasRoom = camera && camera.left < camera.right && camera.bottom < camera.top;
    const bounds = hasRoom ? camera : this.edges;
    return bounds ? keptIn(view, bounds) : view;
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

  /** What is at a point of the page; null while nothing is drawn. */
  under(at: At): Under | null {
    const { canvas } = this;
    if (!this.#shown || !this.#renderer) return null;
    const { scene, things, layers } = this.#shown;
    const [px, py] = this.#pixel(at);
    const number = this.#renderer.pickAt(this.#camera, canvas.width, canvas.height, px, py);
    const ground = this.groundUnder(at);
    const [x, y] = ground ?? [];
    const on = x !== undefined && y !== undefined;
    return {
      thing: things.get(number) ?? null,
      camera: on && layers.cameras ? cameraAt(scene.cameras, x, y, cameraReach) : null,
      region: on && layers.regions ? regionAt(scene.regions, x, y) : null,
      ground,
    };
  }

  /** The point of the ground at a point of the page; null off the map, and while there is none. */
  groundUnder(at: At): [x: number, y: number, z: number] | null {
    if (!this.#shown) return null;
    const { origin, direction } = this.ray(at);
    return groundPoint(this.#shown.terrain, origin, direction);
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

  /** The same, or how high the water over it is where that shows. */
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
    const { x, y, z, distance } = this.#camera;
    const reach = distance * 4;
    const corners = [
      [0, 0],
      [width, 0],
      [width, height],
      [0, height],
    ] as const;
    return corners.map(([px, py]) => {
      const { origin, direction } = ray(this.#camera, width, height, px, py);
      // Where the ray meets the height looked at; a corner above the horizon shows as far as the view reaches.
      const down = direction[2] < -0.05 ? (z - origin[2]) / direction[2] : reach;
      const far = Math.min(down, reach);
      const [atX, atY] = [origin[0] + direction[0] * far, origin[1] + direction[1] * far];
      return Number.isFinite(atX + atY) ? [atX, atY] : [x, y];
    });
  }

  /** The whole map from above, `size` by `size` pixels (see `onPicture`); null while nothing is drawn. */
  async picture(size: number): Promise<ImageData | null> {
    return this.#renderer?.picture(size) ?? null;
  }

  readonly #build = (gl: WebGL2RenderingContext): (() => void) => {
    const shown = this.#shown;
    // A map without terrain has nothing to stand on.
    if (!shown || shown.terrain.columns === 0) return () => {};
    const gone = new AbortController();
    const renderer = new MapRenderer(
      gl,
      shown,
      {
        read: (path, use, { classic, ...how } = {}) => {
          this.#asked.add(fileKey(path));
          const scene = classic ? { ...shown.scene, mode: "sd" as const } : shown.scene;
          return this.#host.read(path, scene, use, { ...how, signal: gone.signal });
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

  #fit(): void {
    const { canvas } = this;
    const scale = window.devicePixelRatio || 1;
    const width = Math.max(1, Math.round(canvas.clientWidth * scale));
    const height = Math.max(1, Math.round(canvas.clientHeight * scale));
    if (canvas.width === width && canvas.height === height) return;
    canvas.width = width;
    canvas.height = height;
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
      if (this.#renderer?.moving) this.#redraw();
    });
  };

  #draw(now: number): void {
    this.#drawn = now;
    this.#urgent = false;
    this.#renderer?.draw(this.#camera, this.canvas.width, this.canvas.height, now);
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
