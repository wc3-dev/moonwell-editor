/**
 * Draws a map on one WebGL2 context: the ground, the cliffs, the placed things and their markers, then the water over
 * them. Textures and models load in the background, nearest the camera first; each that arrives asks for the map to be
 * drawn again. It can also draw the whole map from above into a picture, for the minimap.
 */
import { mat3, mat4 } from "gl-matrix";
import { parseMDX } from "war3-model";
import type { PlacedThing, Scene } from "../../bridge/index.ts";
import { eye, towardCamera, type View, viewProjection } from "../camera.ts";
import type { Layers } from "../layers.ts";
import { foamEmitters, type ShoreKind, shorePieces } from "../shore.ts";
import { edgesOf, type Terrain } from "../terrain.ts";
import { type Batch, cliffBatches, thingBatches } from "./batches.ts";
import { Behind } from "./behind.ts";
import { clearCanvas, makeSolid, setBlending } from "./canvas.ts";
import { type DecalKind, DecalLayer, pavingOf, shadowStrength, shadowsOf } from "./decals.ts";
import { FoamLayer } from "./foam.ts";
import { fogAt, onBlended } from "./fog.ts";
import { FogPass } from "./fogPass.ts";
import { GroundLayer, type SheetKind } from "./ground.ts";
import { type Lighting, lighting, type Shadow } from "./lighting.ts";
import { MarkerLayer } from "./markers.ts";
import { MarksLayer } from "./marks.ts";
import { mirroredTable } from "./mirrored.ts";
import { ModelLayer, type Part } from "./models.ts";
import { Occlusion } from "./occlusion.ts";
import {
  gridSpacing,
  type Overlay,
  type PathingCells,
  PathingTexture,
  pathingMask,
} from "./overlay.ts";
import { PickPass } from "./pickPass.ts";
import { PictureTarget, pictureView } from "./picture.ts";
import { ShadowMap, shadowReach, sunView } from "./shadows.ts";
import { dropSky, makeSky, plainSky, skyTurn } from "./sky.ts";
import { makeGroundTexture, makeTexture, tiles } from "./textures.ts";
import { ripplesPath, WaterLayer } from "./water.ts";

/**
 * What there is to draw. The map view has the only one and changes it, so a renderer made anew after a lost graphics
 * context draws what the one before did.
 */
export type Shown = {
  scene: Scene;
  terrain: Terrain;
  things: readonly PlacedThing[];
  layers: Layers;
  /** The pathing's cells; null while they are not there. */
  pathing: PathingCells | null;
  /** The things with a white diamond over them. */
  highlighted: readonly PlacedThing[];
  /** The trigger name of the region or camera that is drawn white; null for none. */
  marked: string | null;
};

/** What a renderer asks of the view it draws for. */
export type Asks = {
  /** The address of a file of the map or the game, by its path; Classic's own with `classic`, whatever the mode. */
  file(path: string, classic?: boolean): string;
  /** Something has arrived or changed: draw another frame. */
  redraw(): void;
  /** The map looks another way from above. */
  changed(): void;
};

/** What is drawn of the cliffs, all of them before the water, which things blend over (seen in 3.0.1). */
const everyPart: readonly Part[] = ["solid", "blended"];

/** The axes of the camera that looks straight down (see `towardCamera`). */
const fromAbove = mat3.fromValues(0, 0, 1, 1, 0, 0, 0, 1, 0);

export class MapRenderer {
  // HD and Definitive Edition light in linear colour, by the sky too; Classic does not.
  private readonly pbr: boolean;
  private readonly ground: GroundLayer;
  private readonly cliffs: ModelLayer;
  private readonly things: ModelLayer;
  private readonly water: WaterLayer;
  /** Classic's foam along the shore; null in HD and Definitive Edition, whose water is its own. */
  private readonly foam: FoamLayer | null;
  private readonly markers: MarkerLayer;
  private readonly highlight: MarkerLayer;
  private readonly marks: MarksLayer;
  private readonly pathing: PathingTexture;
  private readonly pick: PickPass;
  /** The things drawn as markers: those without a model, and those whose model draws nothing. */
  private bare: PlacedThing[] = [];
  /** The tileset's terrain light (ground and cliffs) and unit light (things) at noon. */
  private readonly terrainLight: Lighting;
  private readonly unitLight: Lighting;
  /** The water's: the units', with an environment map of its own in HD and Definitive Edition. */
  private readonly waterLight: Lighting;
  /** The sun's shadow map (HD and Definitive Edition), and the empty one that stands in while it is drawn. */
  private readonly shadowMap: ShadowMap | null;
  private readonly noShadow: ShadowMap;
  /** What the buildings lay on the ground around them. */
  private readonly paving: DecalLayer;
  /** Classic's shadow pictures of units and items, on the ground and on the water; none in HD and Definitive Edition, which cast shadows instead. */
  private readonly unitShadows: DecalLayer | null;
  private readonly waterShadows: DecalLayer | null;
  /** What lies behind the water, for HD's and Definitive Edition's; null in Classic, whose water only lies over it. */
  private readonly behind: Behind | null;
  /** The dark where surfaces meet, in HD and Definitive Edition. */
  private readonly occlusion: Occlusion | null;
  /** The fog over what is solid; null in Classic, where each surface has it in its own shader. */
  private readonly fogPass: FogPass | null;
  private stopped = false;

  /** @param near Where the camera starts: the models nearest it load first. */
  constructor(
    private readonly gl: WebGL2RenderingContext,
    private readonly shown: Shown,
    private readonly asks: Asks,
    near: [number, number],
  ) {
    const { scene, terrain } = shown;
    const pbr = scene.mode !== "sd";
    this.pbr = pbr;
    this.rest();
    gl.enable(gl.DEPTH_TEST);
    gl.depthFunc(gl.LEQUAL);
    setBlending(gl, pbr);

    this.noShadow = new ShadowMap(gl, 1);
    this.shadowMap = pbr ? new ShadowMap(gl, 4096) : null;
    this.paving = new DecalLayer(gl, terrain);
    this.unitShadows = pbr ? null : new DecalLayer(gl, terrain, shadowStrength);
    this.waterShadows = pbr ? null : new DecalLayer(gl, terrain, shadowStrength, scene.water);
    this.behind = pbr ? new Behind(gl) : null;
    this.occlusion = pbr ? new Occlusion(gl) : null;
    this.fogPass = pbr ? new FogPass(gl) : null;
    this.terrainLight = lighting(scene.lights.terrain, pbr, "terrain");
    this.unitLight = lighting(scene.lights.units, pbr, "units");
    this.waterLight = pbr ? { ...this.unitLight, skyTurn: skyTurn(null) } : this.unitLight;
    const sky = pbr ? plainSky(gl) : null;
    const mirrored = pbr ? mirroredTable(gl) : null;
    for (const light of [this.terrainLight, this.unitLight, this.waterLight]) {
      light.shadow = this.noSun();
      light.sky = sky;
      light.mirrored = mirrored;
    }

    this.ground = new GroundLayer(gl, terrain, scene.textures, pbr);
    this.water = new WaterLayer(gl, terrain, scene.water);
    this.foam = pbr || !scene.water.shore ? null : new FoamLayer(gl, shorePieces(terrain));
    this.markers = new MarkerLayer(gl);
    this.highlight = new MarkerLayer(gl);
    this.marks = new MarksLayer(gl, terrain, scene.regions, scene.cameras, scene.bounds);
    this.pathing = new PathingTexture(gl);
    this.pick = new PickPass(gl);
    this.cliffs = new ModelLayer(gl, terrain, asks.file, asks.redraw, () => {}, pbr);
    this.things = new ModelLayer(gl, terrain, asks.file, asks.redraw, this.isBare, pbr);
    this.cliffs.replace(cliffBatches(scene));
    this.takeThings();
    this.pathing.set(shown.pathing);
    this.update("highlighted");
    this.update("marked");
    void this.load(near);
  }

  /** Whether anything moves (an animation, the water), so the map must be drawn again each frame. */
  get moving(): boolean {
    const { layers } = this.shown;
    return (
      this.things.moving ||
      (layers.terrain && this.cliffs.moving) ||
      (layers.water && (this.water.moving || this.foam?.wanted === true))
    );
  }

  /** Takes over what changed in what is shown. */
  update(part: "layers" | "pathing" | "highlighted" | "marked"): void {
    const { shown } = this;
    if (part === "layers") {
      this.markBare();
      this.layShadows();
      void Promise.all(this.loadDecals());
    }
    if (part === "pathing") this.pathing.set(shown.pathing);
    if (part === "highlighted") this.highlight.mark(shown.highlighted, [1, 1, 1]);
    if (part === "marked") this.marks.select(shown.marked);
    this.asks.redraw();
  }

  /** Draws the placed things as they are now; the models nearest `near` load first. */
  async updateThings(near: [number, number]): Promise<void> {
    this.takeThings();
    this.asks.redraw();
    await Promise.all([this.things.load(near), ...this.loadDecals()]);
    if (!this.stopped) this.asks.changed();
  }

  /**
   * Draws the map as `view` sees it on a canvas of `width` by `height` pixels, its animations and water at `now`
   * (milliseconds, as performance.now gives them).
   */
  draw(view: View, width: number, height: number, now = 0): void {
    const { gl } = this;
    const { layers, scene } = this.shown;
    for (const layer of [this.things, this.cliffs, this.water, this.foam])
      if (layer) layer.time = now / 1000;
    this.things.camera = towardCamera(view);
    const matrix = viewProjection(view, width, height);
    const shadow = this.drawShadows(view);
    const from = eye(view);
    const fog = layers.fog && scene.fog ? fogAt(scene.fog, this.pbr, from) : null;
    const behind = layers.lighting || fog || (layers.water && this.water.wet) ? this.behind : null;
    behind?.drawDepth(width, height, () => this.drawSolid(matrix));
    gl.bindFramebuffer(gl.FRAMEBUFFER, null);
    gl.viewport(0, 0, width, height);
    clearCanvas(gl, 0.05, 0.05, 0.07);

    const frame = { unlit: !layers.lighting, fog: this.pbr ? null : fog, eye: from, shadow };
    // Without light, to work on it, all of the map shows.
    const dark = { ...this.ground.dark, outside: layers.lighting, faint: scene.faintOutside };
    const surface: Lighting = {
      ...this.terrainLight,
      ...frame,
      dark: { ...dark, shadows: layers.shadows && !this.pbr },
      overlay: this.overlay(),
      wireframe: layers.wireframe,
    };
    if (layers.terrain) {
      this.ground.draw(matrix, surface);
      this.cliffs.draw(matrix, surface, everyPart);
      if (layers.kinds.has("unit")) this.paving.draw(matrix, surface);
      if (layers.shadows) this.unitShadows?.draw(matrix, surface);
    }
    const unitLight = {
      ...this.unitLight,
      ...frame,
      dark: { ...dark, shadows: false },
      wireframe: layers.wireframe,
    };
    this.things.draw(matrix, unitLight, ["solid"], this.shows);
    if (behind && layers.lighting) this.occlusion?.draw(matrix, behind);
    this.markers.draw(matrix);
    this.marks.draw(matrix, layers.regions, layers.cameras, layers.bounds);
    if (layers.water) behind?.copyColor();
    if (behind && fog) this.fogPass?.draw(matrix, behind, fog);
    if (layers.water) {
      const light = this.onWater({ ...surface, fog, wireframe: false });
      this.water.draw(matrix, light, behind);
      if (layers.shadows) this.waterShadows?.draw(matrix, light);
      this.foam?.draw(matrix, light);
    }
    this.things.draw(matrix, { ...unitLight, fog: onBlended(fog) }, ["blended"], this.shows);
    gl.disable(gl.DEPTH_TEST);
    this.highlight.draw(matrix);
    gl.enable(gl.DEPTH_TEST);
    makeSolid(gl);
    this.rest();
  }

  /**
   * The number of the placed thing drawn at pixel `px`, `py` (from the canvas's top left), 0 for none: the things and
   * markers drawn again into a hidden picture, each in its number's colour, behind the ground and cliffs while those
   * show.
   */
  pickAt(view: View, width: number, height: number, px: number, py: number): number {
    const { gl } = this;
    const matrix = viewProjection(view, width, height);
    this.pick.begin(width, height);
    // The ground and cliffs only hide what is behind them.
    if (this.shown.layers.terrain) {
      gl.colorMask(false, false, false, false);
      this.ground.draw(matrix, this.terrainLight);
      this.cliffs.draw(matrix, this.terrainLight, ["shape"]);
      gl.colorMask(true, true, true, true);
    }
    gl.disable(gl.BLEND);
    this.things.draw(matrix, this.unitLight, ["numbers"], this.shows);
    this.markers.draw(matrix, true);
    this.rest();
    return this.pick.numberAt(px, py);
  }

  /**
   * The whole map from straight above, `size` by `size` pixels, north up and letterboxed in black: ground, cliffs,
   * water, doodads and destructables, whatever the layers show. It draws what has loaded so far, and casts no shadows.
   */
  picture(size: number): ImageData {
    const { gl } = this;
    const view = pictureView(edgesOf(this.shown.terrain), size);
    this.things.camera = fromAbove;
    const target = new PictureTarget(gl, size);
    const inView = () => gl.viewport(view.x, view.y, view.width, view.height);
    target.begin();
    inView();
    const still = { shadow: this.noSun(), overlay: null, fog: null, eye: view.eye };
    const dark = { ...this.ground.dark, shadows: !this.pbr, outside: false, faint: false };
    const surface = { ...this.terrainLight, ...still, dark };
    this.ground.draw(view.matrix, surface);
    this.cliffs.draw(view.matrix, surface, everyPart);
    const unitLight = { ...this.unitLight, ...still };
    const lasting = ({ kind }: Batch) => kind === "doodad" || kind === "destructable";
    this.things.draw(view.matrix, unitLight, ["solid"], lasting);
    const behind = this.water.wet ? this.behind : null;
    if (behind) {
      target.resolve();
      behind.drawDepth(size, size, () => {
        inView();
        this.drawSolid(view.matrix);
      });
      target.read();
      behind.copyColor();
      target.goOn();
      inView();
    }
    this.water.draw(view.matrix, this.onWater(surface), behind);
    this.things.draw(view.matrix, unitLight, ["blended"], lasting);
    target.resolve();
    this.rest();
    return target.taken();
  }

  dispose(): void {
    this.stopped = true;
    const { gl } = this;
    const { sky, mirrored } = this.terrainLight;
    gl.deleteTexture(mirrored);
    if (sky) dropSky(gl, sky);
    if (this.waterLight.sky && this.waterLight.sky !== sky) dropSky(gl, this.waterLight.sky);
    for (const each of [
      this.shadowMap,
      this.noShadow,
      this.paving,
      this.unitShadows,
      this.waterShadows,
      this.behind,
      this.occlusion,
      this.fogPass,
      this.ground,
      this.water,
      this.foam,
      this.cliffs,
      this.things,
      this.markers,
      this.highlight,
      this.marks,
      this.pathing,
      this.pick,
    ])
      each?.dispose();
  }

  // What loads between two pictures is made at the texture unit in hand: the first, which every pass binds for itself.
  private rest(): void {
    this.gl.activeTexture(this.gl.TEXTURE0);
  }

  private readonly shows = ({ kind }: Batch): boolean => !kind || this.shown.layers.kinds.has(kind);

  // A model that is missing or draws nothing leaves its things as markers.
  private readonly isBare = (batch: Batch): void => {
    const numbers = new Set(batch.numbers);
    this.bare.push(...this.shown.things.filter((thing) => numbers.has(thing.number)));
    this.markBare();
    this.layShadows();
    this.asks.redraw();
  };

  private markBare(): void {
    this.markers.mark(this.bare.filter((thing) => this.shown.layers.kinds.has(thing.kind)));
  }

  private takeThings(): void {
    const { things } = this.shown;
    this.bare = things.filter((thing) => !thing.model);
    this.markBare();
    this.paving.lay(pavingOf(things));
    this.layShadows();
    this.things.replace(thingBatches(things));
  }

  // The shadows of the kinds that show; a thing without a model has none (seen in 3.0.1).
  private layShadows(): void {
    const { things, layers } = this.shown;
    const bare = new Set(this.bare);
    const shown = things.filter((thing) => layers.kinds.has(thing.kind) && !bare.has(thing));
    this.unitShadows?.lay(shadowsOf(shown));
    this.waterShadows?.lay(shadowsOf(shown.filter(({ shadow }) => shadow?.onWater)));
  }

  private overlay(): Overlay {
    const { layers, terrain } = this.shown;
    return {
      grid: gridSpacing(layers.grid),
      mask: pathingMask(layers.pathing),
      cells: this.pathing.texture,
      origin: [terrain.left, terrain.bottom],
    };
  }

  // The water and its foam have the units' light (seen in 3.0.1 in Classic), HD's and Definitive Edition's with a sky of its own.
  private onWater(surface: Lighting): Lighting {
    const { toward, color, ambient, sky, skyTurn, skyStrength, skyGain } = this.waterLight;
    return { ...surface, toward, color, ambient, sky, skyTurn, skyStrength, skyGain };
  }

  // The ground, cliffs and things that show, for their depth and the ways they face, without the shadow map, which may be being drawn.
  private drawSolid(matrix: mat4): void {
    const shadow = this.noSun();
    if (this.shown.layers.terrain) {
      this.ground.draw(matrix, { ...this.terrainLight, shadow, facing: true });
      this.cliffs.draw(matrix, { ...this.terrainLight, shadow, facing: true }, ["shape"]);
    }
    this.things.draw(matrix, { ...this.unitLight, shadow, facing: true }, ["shape"], this.shows);
  }

  // A light with no shadows: the empty map stands in, as a sampler of shadows must have one to read.
  private noSun(): Shadow {
    return { texture: this.noShadow.texture, matrix: mat4.create(), on: false };
  }

  // The sun's view of the ground, cliffs and models around the camera's target, into the shadow map, which the frame's
  // lights then read. Drawn with the empty map bound, so the map is not read while it is drawn.
  private drawShadows(view: View): Shadow {
    const { layers } = this.shown;
    const map = this.shadowMap;
    if (!map || !layers.shadows || !layers.lighting) return this.noSun();
    const target: [number, number, number] = [view.x, view.y, view.z];
    const matrix = sunView(target, this.terrainLight.toward, shadowReach(view.distance));
    map.begin();
    this.drawSolid(matrix);
    map.end();
    return { texture: map.texture, matrix, on: true };
  }

  private async load(near: [number, number]): Promise<void> {
    const start = performance.now();
    await Promise.all([
      ...this.loadGround(),
      this.loadSky(),
      this.loadRipples(),
      // The water's first frame with the ground; the rest after, so the models need not wait for them.
      this.loadWater(0, 1),
      ...this.loadDecals(),
    ]);
    if (this.stopped) return;
    performance.measure("map ground", { start });
    this.asks.changed();
    void this.loadWater(1);
    void this.loadFoam();
    await Promise.all([this.cliffs.load(near), this.things.load(near)]);
    if (this.stopped) return;
    performance.measure("map models", { start });
    this.asks.changed();
  }

  private loadGround(): Promise<unknown>[] {
    const { textures } = this.shown.scene;
    return textures.flatMap(({ path }, index) => {
      // Beside an HD texture lie its normal map and its roughness and metal.
      const { bumps, gloss } = this.beside(path);
      const kinds: [SheetKind, string][] = [["sheet", path]];
      if (bumps && gloss) kinds.push(["bumps", bumps], ["gloss", gloss]);
      return kinds.map(async ([kind, path]) => {
        const srgb = this.pbr && kind === "sheet";
        const sheet = await this.made(path, (data) => makeGroundTexture(this.gl, data, srgb));
        if (sheet) this.ground.setSheet(index, sheet, kind);
      });
    });
  }

  // Where the normal map and the roughness and metal of a texture of the ground are; none beside one of Classic's.
  private beside(path: string): { bumps?: string; gloss?: string } {
    const map = (name: string) => path.replace(/_diffuse(\.[a-z]+)$/i, `_${name}$1`);
    return this.pbr && map("normal") !== path ? { bumps: map("normal"), gloss: map("orm") } : {};
  }

  // Loads what lies on the ground and is not loaded yet.
  private loadDecals(): Promise<void>[] {
    return [this.paving, this.unitShadows, this.waterShadows].flatMap((layer) =>
      (layer?.wanted ?? []).map(async (path) => {
        const files = Object.entries({ picture: path, ...this.beside(path) });
        const textures = await Promise.all(
          files.map(async ([kind, file]) => {
            const srgb = this.pbr && kind === "picture";
            const texture = await this.made(file, (data) =>
              makeTexture(this.gl, data, undefined, srgb),
            );
            return [kind, texture] as const;
          }),
        );
        const made = textures.filter((each): each is [DecalKind, WebGLTexture] => each[1] !== null);
        if (made.length > 0) layer?.take(path, Object.fromEntries(made));
      }),
    );
  }

  // The environment maps, the water's its own.
  private async loadSky(): Promise<void> {
    if (!this.pbr) return;
    const { sky, waterSky } = this.shown.scene.lights;
    const plain = this.terrainLight.sky;
    const [land, water] = await Promise.all(
      [sky, waterSky].map((path) => this.made(path, (data) => makeSky(this.gl, data))),
    );
    if (this.stopped) return;
    if (land) {
      this.terrainLight.sky = land;
      this.unitLight.sky = land;
    }
    this.waterLight.sky = water ?? land ?? plain;
    if (plain && land) dropSky(this.gl, plain);
  }

  private async loadRipples(): Promise<void> {
    if (!this.pbr) return;
    const ripples = await this.made(ripplesPath, (data) => makeTexture(this.gl, data, tiles));
    if (ripples) this.water.setRipples(ripples);
  }

  // The frames of the water's texture from one to before another, one after the other.
  private async loadWater(from: number, to?: number): Promise<void> {
    const paths = this.water.framePaths(this.pbr).slice(from, to);
    for (const [index, path] of paths.entries()) {
      const frame = await this.made(path, (data) => makeTexture(this.gl, data, tiles, this.pbr));
      if (frame) this.water.setFrame(from + index, frame);
    }
  }

  // The foam's models and picture, when there is shore for them.
  private async loadFoam(): Promise<void> {
    const { foam } = this;
    const { shore } = this.shown.scene.water;
    if (!foam?.wanted || !shore) return;
    const kinds: ShoreKind[] = ["straight", "inside", "outside"];
    const read = await Promise.all(
      kinds.map((kind) => this.made(shore[kind], (data) => foamEmitters(parseMDX(data)))),
    );
    const named = read.flatMap((emitters) => emitters ?? [])[0]?.texture ?? "";
    const picture = await this.made(shore.texture || named, (data) => makeTexture(this.gl, data));
    if (!picture) return;
    for (const [index, kind] of kinds.entries()) foam.setEmitters(kind, read[index] ?? []);
    foam.setPicture(picture);
  }

  // What is made of a file, and asks for it to be drawn; null for no file, one that cannot be read, or once stopped.
  private async made<T>(path: string, make: (data: ArrayBuffer) => T | null): Promise<T | null> {
    if (!path) return null;
    try {
      const response = await fetch(this.asks.file(path));
      const data = response.ok ? await response.arrayBuffer() : null;
      const made = data && !this.stopped ? make(data) : null;
      if (made) this.asks.redraw();
      return made;
    } catch {
      return null;
    }
  }
}
