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
import { fitToScreen } from "./canvasSize.ts";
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
  onlyShipsAt,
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
/** How far over the ground the camera flies at least: from there none of the ground before it is too near to be drawn. */
const overGround = 64;
/** How high over the ground it flies at most. */
const highest = 20_000;
/** How far away the ground in the middle of the view is at most for the camera to go by it. */
const anchorReach = 10_000;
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
      // What it asked for before may be of no use now, as another mode's textures are.
      this.#asked.clear();
      this.#gl ??= new GlHost(this.canvas, this.#build);
      this.#gl.make();
    }
    if (kept) this.look(this.#camera);
    else this.move(this.#camera);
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

  /**
   * Moves the camera, as far as it may go, and while it is locked at the game camera's distance and angles. It looks at the
   * ground, whatever height it is asked to look at.
   */
  move(to: View): void {
    this.look(this.#locked ? { ...to, ...game } : to);
  }

  /** The same for one look from elsewhere, such as through a camera of the map: a lock counts again with the next move. */
  look(to: View): void {
    const terrain = this.#shown?.terrain;
    const kept = this.#kept(to);
    this.#aloft = false;
    this.#goTo(terrain ? { ...kept, z: groundAt(terrain, kept.x, kept.y) } : kept);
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
    const height = Math.min(Math.max(z, ground + overGround), ground + highest);
    const over = { ...flown, z: flown.z + height - z };
    const forward = vec3.subtract(vec3.create(), [over.x, over.y, over.z], eye(over));
    const point = groundPoint(terrain, eye(over), vec3.normalize(forward, forward));
    const hit = point && anchored(over, point);
    // Where a pan would not let it look, it does not hold on to the ground either.
    this.#aloft = !hit || hit.distance > anchorReach || this.#kept(hit) !== hit;
    if (hit && !this.#aloft) this.#goTo(hit);
    else {
      const distance = Math.min(Math.max(over.distance, airNearest), airFurthest);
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
    this.#limited = limited;
    this.look(this.#camera);
  }

  /** Whether the camera stays at the game camera's distance and angles, and only goes over the ground. */
  get locked(): boolean {
    return this.#locked;
  }

  set locked(locked: boolean) {
    this.#locked = locked;
    if (locked) this.move(this.#camera);
  }

  /** Moves the camera over a rectangle of the map, far enough away to see all of it, but no nearer than it needs to be. */
  frame(rect: MapRect): void {
    const { pitch } = this.#camera;
    // From the horizon, or from below, it would not see what lies on the ground.
    const from = this.#aloft ? { ...this.#camera, pitch: Math.max(pitch, lookDown) } : this.#camera;
    // Where the camera can look, with as much around it as shows what lies further out.
    const { x, y } = this.#kept(framed(from, rect));
    const across = Math.max(x - rect.left, rect.right - x);
    const up = Math.max(y - rect.bottom, rect.top - y);
    const around = { left: x - across, bottom: y - up, right: x + across, top: y + up };
    const to = framed(from, around);
    this.move({ ...to, distance: Math.max(to.distance, Math.min(from.distance, near)) });
  }

  /** Moves the camera so far from the map that all of it shows. */
  frameMap(): void {
    if (this.edges) this.move(framed(this.#camera, this.edges));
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

  /** The middle of the things chosen, which the camera turns round; null while there are none. */
  get pivot(): [x: number, y: number, z: number] | null {
    const shown = this.#shown;
    const middles = (shown?.chosen ?? []).flatMap((number) => {
      const thing = shown?.things.get(number);
      return thing ? [this.middleOf(thing)] : [];
    });
    if (middles.length === 0) return null;
    const middle = (axis: 0 | 1 | 2) => {
      const all = middles.map((each) => each[axis]);
      const least = all.reduce((a, b) => Math.min(a, b), Infinity);
      return (least + all.reduce((a, b) => Math.max(a, b), -Infinity)) / 2;
    };
    return [middle(0), middle(1), middle(2)];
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
      camera:
        ground && layers.cameras
          ? cameraAt(scene.cameras, ground[0], ground[1], cameraReach)
          : null,
      region: surface && layers.regions ? regionAt(scene.regions, surface[0], surface[1]) : null,
      ground,
    };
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

  /** Whether ships float at a point and nothing walks; nowhere while the pathing is not there (`setPathing`). */
  onlyShipsAt(x: number, y: number): boolean {
    return this.#shown !== null && onlyShipsAt(this.#shown, x, y);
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

  /** The whole map from above, `size` by `size` pixels (see `onPicture`); null while nothing is drawn, and for no pixels. */
  async picture(size: number): Promise<ImageData | null> {
    if (size < 1) return null;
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
    if (!fitToScreen(this.canvas)) return;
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
