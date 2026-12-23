import type { CameraMark, MapRect, PlacedThing, RegionMark, Scene } from "../bridge/index.ts";
import { ray, type View } from "./camera.ts";
import { GlHost } from "./gl/host.ts";
import { readPathing } from "./gl/overlay.ts";
import { MapRenderer, type Shown } from "./gl/renderer.ts";
import { groundPoint } from "./groundRay.ts";
import { allLayers, type Layers } from "./layers.ts";
import { cameraAt, regionAt } from "./picking.ts";
import { steer } from "./steering.ts";
import { edgesOf, groundAt, readTerrain, type Terrain } from "./terrain.ts";

/** What the view needs of the page it is in, and what it tells it. */
export type Host = {
  /** The address of a file of the map or the game, by its path, as the scene's graphics mode and tileset have it. */
  file(path: string, scene: Pick<Scene, "mode" | "tileset">): string;
  /** The camera moved, or the view has another size. */
  moved(): void;
  /** The map looks another way from above (`picture`): there is another, or more of it has loaded. */
  changed(): void;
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

/** What draws: the graphics card, the processor in its place (slow), or nothing in a browser without WebGL2. */
export type Graphics = "card" | "software" | "none";

/** The game's own camera looks down 56 degrees from 1650 away (angle of attack 304). */
const game = { distance: 1650, yaw: 0, pitch: (56 * Math.PI) / 180 };
/** How near the mouse must be to a camera's target to be on it, in world units. */
const cameraReach = 96;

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
  #camera: View = { x: 0, y: 0, z: 0, ...game };
  #map = "";
  #frame = 0;
  #attached = false;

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
    sized.observe(this.canvas);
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
   * Shows a map as the core has it now. The same scene again only takes over the placed things. The camera starts over
   * player 1's start location, else the map's middle, and stays where it is when the map is the one it is over already.
   * @param map Which map it is.
   * @param ground The scene's ground, as the core gives its bytes.
   */
  show(map: string, scene: Scene, ground: ArrayBuffer, things: readonly PlacedThing[]): void {
    if (this.#shown?.scene === scene) {
      if (this.#shown.things === things) return;
      Object.assign(this.#shown, { things, highlighted: [] });
      void this.#renderer?.updateThings([this.#camera.x, this.#camera.y]);
      return;
    }
    const terrain = readTerrain(ground, scene.left, scene.bottom);
    const same = map === this.#map;
    this.#shown = {
      scene,
      terrain,
      things,
      layers: this.#layers,
      pathing: (same && this.#shown?.pathing) || null,
      highlighted: [],
      marked: null,
    };
    if (!same) this.#camera = { ...startOf(things, terrain), ...game };
    this.#map = map;
    this.#gl ??= new GlHost(this.canvas, this.#build);
    this.#gl.make();
    this.move(this.#camera);
  }

  /** Which map it shows, as `show` was told; "" for none. */
  get map(): string {
    return this.#map;
  }

  /** Shows nothing. */
  clear(): void {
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

  /** Draws a white diamond over each of these things. */
  highlight(things: readonly PlacedThing[]): void {
    this.#change("highlighted", things);
  }

  /** Draws the region or camera with this trigger name white; null for none. */
  mark(ref: string | null): void {
    this.#change("marked", ref);
  }

  /** Where the camera is and looks. */
  get camera(): View {
    return this.#camera;
  }

  /** Moves the camera. It looks at the ground, whatever height it is asked to look at. */
  move(to: View): void {
    const terrain = this.#shown?.terrain;
    this.#camera = terrain ? { ...to, z: groundAt(terrain, to.x, to.y) } : to;
    this.#host.moved();
    this.#redraw();
  }

  /** The map's edges; null while there is none. */
  get edges(): MapRect | null {
    return this.#shown && edgesOf(this.#shown.terrain);
  }

  /** What is at a point of the page, given as a mouse event gives it; null while nothing is drawn. */
  under(at: { clientX: number; clientY: number }): Under | null {
    const { canvas } = this;
    if (!this.#shown || !this.#renderer) return null;
    const { scene, terrain, things, layers } = this.#shown;
    const box = canvas.getBoundingClientRect();
    const scale = canvas.width / Math.max(box.width, 1);
    const [px, py] = [(at.clientX - box.left) * scale, (at.clientY - box.top) * scale];
    const number = this.#renderer.pickAt(this.#camera, canvas.width, canvas.height, px, py);
    const { origin, direction } = ray(this.#camera, canvas.width, canvas.height, px, py);
    const ground = groundPoint(terrain, origin, direction);
    const [x, y] = ground ?? [];
    const on = x !== undefined && y !== undefined;
    return {
      thing: things[number - 1] ?? null,
      camera: on && layers.cameras ? cameraAt(scene.cameras, x, y, cameraReach) : null,
      region: on && layers.regions ? regionAt(scene.regions, x, y) : null,
      ground,
    };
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
  picture(size: number): ImageData | null {
    return this.#renderer?.picture(size) ?? null;
  }

  readonly #build = (gl: WebGL2RenderingContext): (() => void) => {
    const shown = this.#shown;
    // A map without terrain has nothing to stand on.
    if (!shown || shown.terrain.columns === 0) return () => {};
    const renderer = new MapRenderer(
      gl,
      shown,
      {
        file: (path, classic) =>
          this.#host.file(path, classic ? { ...shown.scene, mode: "sd" } : shown.scene),
        redraw: this.#redraw,
        changed: this.#host.changed,
      },
      [this.#camera.x, this.#camera.y],
    );
    this.#renderer = renderer;
    this.#redraw();
    return () => {
      this.#renderer = null;
      renderer.dispose();
    };
  };

  #change<Part extends "layers" | "pathing" | "highlighted" | "marked">(
    part: Part,
    to: Shown[Part],
  ): void {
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
      this.#draw(now);
      // Animations and water keep it drawing, a frame at a time.
      if (this.#renderer?.moving) this.#redraw();
    });
  };

  #draw(now: number): void {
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
