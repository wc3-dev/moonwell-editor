/**
 * Draws a map on one WebGL2 context: the ground, the cliffs and the placed things, the water over them, and last what the
 * editor shows see-through. Textures and models load in the background, nearest the camera first; each that arrives asks for
 * the map to be drawn again. It can also draw the whole map from above into a picture, for the minimap.
 */
import { mat3, mat4, vec3 } from "gl-matrix";
import { type PlacedThing, thingRules } from "../../bridge/index.ts";
import { eye, towardCamera, type View, viewProjection } from "../camera.ts";
import { shorePieces } from "../shore.ts";
import { type Changed, heightAt, type Shown } from "../shown.ts";
import { edgesOf, wholeOf } from "../terrain.ts";
import {
  type Batch,
  cliffBatches,
  helperOf,
  instanceMatrix,
  keyOf,
  shoreBatches,
  thingBatches,
} from "./batches.ts";
import { setBlending } from "./canvas.ts";
import { acrossOf, type Circle, CircleLayer } from "./circles.ts";
import { ClassicReaches } from "./classicReach.ts";
import { rgb } from "./color.ts";
import { type DecalKind, DecalLayer, pavingOf, shadowStrength, shadowsOf } from "./decals.ts";
import { fogAt, onBlended } from "./fog.ts";
import { FogPass } from "./fogPass.ts";
import { GroundLayer, type SheetKind } from "./ground.ts";
import { Land } from "./land.ts";
import type { Lighting, Shadow } from "./lighting.ts";
import { Lights, type LitBy } from "./lights.ts";
import { MarksLayer } from "./marks.ts";
import { mirroredTable } from "./mirrored.ts";
import { ModelKit } from "./modelKit.ts";
import { type Files, loadModel } from "./modelStore.ts";
import { ModelLayer, type Part } from "./models.ts";
import { Occlusion } from "./occlusion.ts";
import { gridSpacing, type Overlay, PathingTexture, pathingMask } from "./overlay.ts";
import { PickPass } from "./pickPass.ts";
import { pictureOf, pictureView } from "./picture.ts";
import { paintOf, RegionTextures } from "./regions.ts";
import { ShadowMap, shadowReach, sunView } from "./shadows.ts";
import { makeSky, type SkyMaps } from "./sky.ts";
import { Target } from "./target.ts";
import { loadTexture, type Make } from "./textureFile.ts";
import { makeGroundTexture, makeTexture, tiles } from "./textures.ts";
import { ripplesPath, WaterLayer } from "./water.ts";

/** What a renderer asks of the view it draws for. */
export type Asks = Pick<Files, "read"> & {
  /** Something has arrived or changed: draw another frame. */
  redraw(): void;
  /** The map looks another way from above. */
  changed(): void;
};

/** What is drawn of the cliffs, all of them before the water, which things blend over (seen in 3.0.1). */
const everyPart: readonly Part[] = ["solid", "blended"];

const isCliff = ({ cliff }: Batch): boolean => cliff;
const isShore = (batch: Batch): boolean => !isCliff(batch);

/**
 * How strong what is not on the map is drawn over it: things as they would stand there, World Editor's box over one that
 * shows nothing itself (the alpha of its ClickHelperColor), and the selection circles while they are faint.
 */
const strengths = { ghosts: 0.5, helpers: 96 / 255, circles: 0.3 };

/** How long the sides of the images are at most that the ground shows with at first: it is all over the view, and has few. */
const groundSide = 512;

/** The colour around the map. */
const around = [0.05, 0.05, 0.07] as const;

/** The axes of the camera that looks straight down (see `towardCamera`). */
const fromAbove = mat3.fromValues(0, 0, 1, 1, 0, 0, 0, 1, 0);

/** The light on the water and its foam: the units' (seen in 3.0.1 in Classic), HD's and Definitive Edition's with a sky of its own. */
function onWater(surface: Lighting, { water }: LitBy): Lighting {
  const { toward, color, ambient, sky, skyTurn, skyStrength, skyGain } = water;
  return { ...surface, toward, color, ambient, sky, skyTurn, skyStrength, skyGain };
}

/** Those of a layer's things that show nothing. */
const bareOf = (models: ModelLayer): PlacedThing[] => models.bare.flatMap(({ things }) => things);

export class MapRenderer {
  // HD and Definitive Edition light in linear colour, by the sky too; Classic does not.
  private readonly pbr: boolean;
  /** The terrain on the card, by which all below are drawn. */
  private readonly land: Land;
  /** The table of what a surface mirrors (mirrored.ts); null in Classic. */
  private readonly mirrored: WebGLTexture | null;
  private readonly ground: GroundLayer;
  private readonly kit: ModelKit;
  /** The terrain's own models: the cliffs, and in Classic the shore's, which give off the foam. */
  private readonly terrainModels: ModelLayer;
  private readonly things: ModelLayer;
  private readonly ghosts: ModelLayer;
  /** World Editor's box over those of the things, and of the ghosts, that show nothing themselves, to be seen and picked by. */
  private readonly helpers: ModelLayer;
  private readonly ghostHelpers: ModelLayer;
  private readonly water: WaterLayer;
  private readonly marks: MarksLayer;
  /** The selection circles around the things chosen, and whether they lie as those stand now. */
  private readonly circles: CircleLayer;
  private circled = false;
  /** How large the circles are in Classic, for HD and Definitive Edition; null in Classic itself. */
  private readonly classic: ClassicReaches | null;
  private readonly pathing: PathingTexture;
  private readonly regions: RegionTextures;
  private readonly pick: PickPass;
  private readonly lights: Lights;
  /** The sun's shadow map (HD and Definitive Edition), and the empty one that stands in while it is drawn. */
  private readonly shadowMap: ShadowMap | null;
  private readonly noShadow: ShadowMap;
  /** What the buildings lay on the ground around them. */
  private readonly paving: DecalLayer;
  /** Classic's shadow pictures of units and items, on the ground and on the water; none in HD and Definitive Edition, which cast shadows instead. */
  private readonly unitShadows: DecalLayer | null;
  private readonly waterShadows: DecalLayer | null;
  /** What a frame is drawn into. HD's and Definitive Edition's water reads what lies behind it from there; Classic's only lies over it. */
  private readonly target: Target;
  /** The dark where surfaces meet, in HD and Definitive Edition. */
  private readonly occlusion: Occlusion | null;
  /** The fog over what is solid; null in Classic, where each surface has it in its own shader. */
  private readonly fogPass: FogPass | null;
  private stopped = false;
  private loaded = false;

  /** @param near Where the camera starts: the models nearest it load first. */
  constructor(
    private readonly gl: WebGL2RenderingContext,
    private readonly shown: Shown,
    private readonly asks: Asks,
    near: readonly [x: number, y: number],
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
    this.land = new Land(gl, terrain, !pbr);
    const { land } = this;
    this.paving = new DecalLayer(gl, land);
    this.unitShadows = pbr ? null : new DecalLayer(gl, land, shadowStrength);
    this.waterShadows = pbr ? null : new DecalLayer(gl, land, shadowStrength, scene.water);
    this.target = new Target(gl, pbr);
    this.occlusion = pbr ? new Occlusion(gl) : null;
    this.fogPass = pbr ? new FogPass(gl) : null;
    this.mirrored = pbr ? mirroredTable(gl) : null;
    this.lights = new Lights(
      gl,
      this.mirrored,
      scene.lights,
      (path) => this.sky(path),
      () => this.noSun(),
    );

    this.ground = new GroundLayer(gl, land, scene.textures, pbr);
    this.water = new WaterLayer(gl, land, scene.water);
    this.marks = new MarksLayer(gl);
    this.circles = new CircleLayer(gl);
    this.classic = pbr
      ? new ClassicReaches((path, pose) => loadModel(asks, path, pose, "sd", true), this.arrived)
      : null;
    this.pathing = new PathingTexture(gl);
    this.regions = new RegionTextures(gl);
    this.pick = new PickPass(gl);
    const redraw = () => asks.redraw();
    this.kit = new ModelKit(gl, { read: asks.read, sharper: redraw }, scene.mode);
    const models = (arrived: () => void, failed: () => void) =>
      new ModelLayer(gl, land, this.kit, arrived, () => {
        failed();
        redraw();
      });
    this.terrainModels = models(redraw, () => {});
    this.things = models(this.arrived, () => {
      this.help(this.helpers, this.things);
      this.layShadows();
    });
    this.ghosts = models(redraw, () => this.help(this.ghostHelpers, this.ghosts));
    this.helpers = models(this.arrived, () => {});
    this.ghostHelpers = models(redraw, () => {});
    this.takeTerrainModels();
    this.takeThings();
    this.pathing.set(shown.pathing);
    for (const part of ["chosen", "marked", "outlines", "ghosts"] as const) {
      this.update(part);
    }
    void this.load(near);
  }

  /** Whether the map it was made for has yet to arrive in whole. */
  get loading(): boolean {
    return !this.loaded;
  }

  /** Whether anything moves (an animation, the water), so the map must be drawn again each frame. */
  get moving(): boolean {
    const { layers } = this.shown;
    return (
      [this.things, this.helpers].some((models) => models.moves(this.shows)) ||
      [this.ghosts, this.ghostHelpers].some((models) => models.moves(() => true)) ||
      (layers.terrain && this.terrainModels.moves(isCliff)) ||
      (layers.water && (this.water.moving || this.terrainModels.moves(isShore)))
    );
  }

  /** Takes over what changed in what is shown. */
  update(
    part:
      | "layers"
      | "lights"
      | "pathing"
      | "chosen"
      | "faint"
      | "marked"
      | "drafts"
      | "ghosts"
      | "outlines",
  ): void {
    const { shown } = this;
    if (part === "lights") void this.light();
    if (part === "layers" || part === "chosen") this.circled = false;
    if (part === "layers") {
      this.layShadows();
      void Promise.all(this.loadDecals());
    }
    if (part === "pathing") this.pathing.set(shown.pathing);
    if (part === "marked") this.marks.mark(shown);
    if (part === "marked" || part === "drafts") this.takeRegions();
    if (part === "outlines") this.marks.outline(shown.outlines, shown.terrain);
    if (part === "ghosts") {
      const { ghosts } = shown;
      const [first] = ghosts;
      this.ghosts.replace(thingBatches(ghosts, this.ghosts.batches));
      this.help(this.ghostHelpers, this.ghosts);
      void this.ghosts.load([first?.x ?? 0, first?.y ?? 0]);
    }
    this.asks.redraw();
  }

  /** Takes over what an edit changed. The models new on the map load nearest `near` first. */
  async take(changed: Changed, near: readonly [x: number, y: number]): Promise<void> {
    const { shown, land } = this;
    const { ground, cliffs, things, marks, pathing } = changed;
    if (ground === "all") {
      land.replace(shown.terrain);
      this.ground.setTextures(shown.scene.textures);
    } else if (ground) {
      land.patch(ground);
      if (ground.tiles) this.ground.fill();
    }
    // What lies on tiles of some kind lies on others now.
    const tiles = ground === "all" || ground?.tiles;
    const dry = !this.water.wet;
    if (tiles) this.water.fill();
    // No picture of the water was asked for while there was none.
    const floods = dry && this.water.wet;
    if (cliffs || (ground && !this.pbr)) this.takeTerrainModels();
    if (ground) {
      this.terrainModels.level(ground === "all" ? wholeOf(shown.terrain) : ground.area);
    }
    if (things) this.takeThings();
    else if (tiles) this.layDecals();
    if (marks || ground) this.marks.mark(shown);
    if (marks) this.takeRegions();
    if (ground) this.marks.outline(shown.outlines, shown.terrain);
    if (things || ground) this.circled = false;
    if (pathing) this.pathing.set(shown.pathing);
    this.asks.redraw();
    await Promise.all([
      ...(ground === "all" ? this.loadGround() : []),
      ...(floods ? [this.loadWater(0, 1)] : []),
      this.terrainModels.load(near),
      this.things.load(near),
      ...this.loadDecals(),
    ]);
    if (this.stopped) return;
    this.asks.changed();
    if (floods) void this.loadWater(1);
  }

  /**
   * Draws the map as `view` sees it on a canvas of `width` by `height` pixels, its animations and water at `now`
   * (milliseconds, as performance.now gives them).
   */
  draw(view: View, width: number, height: number, now = 0): void {
    const { layers, scene } = this.shown;
    const { things, ghosts, helpers, ghostHelpers } = this;
    const models = [this.terrainModels, things, helpers, ghosts, ghostHelpers];
    for (const layer of [...models, this.water]) layer.time = now / 1000;
    for (const layer of models) layer.camera = towardCamera(view);
    const matrix = viewProjection(view, width, height);
    const shadow = this.drawShadows(view);
    const from = eye(view);
    const fog = layers.fog && scene.fog ? fogAt(scene.fog, this.pbr, from) : null;
    const { target } = this;
    const { faces } = target;
    target.begin(width, height, around);

    const frame = { unlit: !layers.lighting, fog: this.pbr ? null : fog, eye: from, shadow };
    // Without light, to work on it, all of the map shows.
    const dark = { ...this.land.dark, outside: layers.lighting, faint: scene.faintOutside };
    const surface: Lighting = {
      ...this.lights.now.terrain,
      ...frame,
      dark: { ...dark, shadows: layers.shadows && !this.pbr },
      overlay: this.overlay(),
      wireframe: layers.wireframe,
    };
    if (layers.terrain) {
      this.ground.draw(matrix, surface);
      this.terrainModels.draw(matrix, surface, everyPart, isCliff, faces);
      faces(false);
      if (layers.kinds.has("unit")) this.paving.draw(matrix, surface);
      if (layers.shadows) this.unitShadows?.draw(matrix, surface);
    }
    const unitLight = {
      ...this.lights.now.units,
      ...frame,
      dark: { ...dark, shadows: false },
      wireframe: layers.wireframe,
    };
    things.draw(matrix, unitLight, ["solid"], this.shows, faces);
    faces(false);
    const behind = this.pbr && (layers.lighting || fog || this.wet) ? target : null;
    behind?.copyShape();
    if (behind && layers.lighting) this.occlusion?.draw(matrix, behind);
    this.marks.draw(matrix, layers);
    if (this.wet) behind?.copyColor();
    if (behind && fog) this.fogPass?.draw(matrix, behind, fog);
    if (layers.water) {
      const light = onWater({ ...surface, fog, wireframe: false }, this.lights.now);
      this.water.draw(matrix, light, behind);
      if (layers.shadows) this.waterShadows?.draw(matrix, light);
      this.terrainModels.draw(matrix, light, ["blended"], isShore);
    }
    if (!this.circled) this.layCircles();
    this.circles.draw(matrix, this.shown.faint ? strengths.circles : 1);
    things.draw(matrix, { ...unitLight, fog: onBlended(fog) }, ["blended"], this.shows);
    this.drawFaint([helpers], strengths.helpers, matrix, unitLight, this.shows);
    this.drawFaint([ghosts, ghostHelpers], strengths.ghosts, matrix, unitLight);
    target.show();
    this.rest();
  }

  // Draws models over all there is so far as they would stand there, and then has that show through them.
  private drawFaint(
    models: readonly ModelLayer[],
    strength: number,
    viewProjection: mat4,
    light: Lighting,
    shown?: (batch: Batch) => boolean,
  ): void {
    if (models.every(({ batches }) => batches.length === 0)) return;
    this.target.copyColor();
    for (const layer of models) layer.draw(viewProjection, light, ["solid", "blended"], shown);
    this.target.fade(strength);
  }

  /**
   * The number of the placed thing drawn at pixel `px`, `py` (from the canvas's top left), 0 for none: the things, with the
   * boxes over those that show nothing, drawn again into a hidden picture, each in its number's colour, behind the ground and
   * cliffs while those show.
   */
  pickAt(view: View, width: number, height: number, px: number, py: number): number {
    const { gl } = this;
    const matrix = viewProjection(view, width, height);
    const { terrain, units } = this.lights.now;
    this.pick.begin(width, height);
    // The ground and cliffs only hide what is behind them.
    if (this.shown.layers.terrain) {
      gl.colorMask(false, false, false, false);
      this.ground.draw(matrix, terrain);
      this.terrainModels.draw(matrix, terrain, ["shape"], isCliff);
      gl.colorMask(true, true, true, true);
    }
    gl.disable(gl.BLEND);
    for (const layer of [this.things, this.helpers]) {
      layer.draw(matrix, units, ["numbers"], this.shows);
    }
    this.rest();
    return this.pick.numberAt(px, py);
  }

  /**
   * The whole map from straight above, `size` by `size` pixels, north up and letterboxed in black: ground, cliffs,
   * water, doodads and destructables, whatever the layers show, but nothing that World Editor alone would. It is noon on it,
   * whatever hour the view shows. It draws what has loaded so far, and casts no shadows.
   */
  async picture(size: number): Promise<ImageData> {
    const { gl } = this;
    const view = pictureView(edgesOf(this.shown.terrain), size);
    this.things.camera = fromAbove;
    const target = new Target(gl, this.pbr);
    const { faces } = target;
    target.begin(size, size, [0, 0, 0]);
    gl.viewport(view.x, view.y, view.width, view.height);
    const still = { shadow: this.noSun(), overlay: null, fog: null, eye: view.eye };
    const dark = { ...this.land.dark, shadows: !this.pbr, outside: false, faint: false };
    const { noon } = this.lights;
    const surface = { ...noon.terrain, ...still, dark };
    this.ground.draw(view.matrix, surface);
    this.terrainModels.draw(view.matrix, surface, everyPart, isCliff, faces);
    const unitLight = { ...noon.units, ...still };
    const lasting = ({ kind, model }: Batch) =>
      (kind === "doodad" || kind === "destructable") && model !== thingRules.unknownModel;
    this.things.draw(view.matrix, unitLight, ["solid"], lasting, faces);
    faces(false);
    const behind = this.pbr && this.water.wet ? target : null;
    behind?.copyShape();
    behind?.copyColor();
    this.water.draw(view.matrix, onWater(surface, noon), behind);
    this.things.draw(view.matrix, unitLight, ["blended"], lasting);
    const pixels = target.pixels();
    target.dispose();
    this.rest();
    return pictureOf(await pixels, size);
  }

  /**
   * Where the middle of a thing's body is, of one that is on the map or one that stands as it would: its place where its model
   * has none, or has not loaded.
   */
  middleOf(thing: PlacedThing): [x: number, y: number, z: number] {
    const middle =
      this.things.middleOf(keyOf(thing)) ?? this.helpers.middleOf(keyOf(helperOf(thing)));
    const { x, y, z } = thing;
    if (!middle) return [x, y, z];
    const [atX = x, atY = y, atZ = z] = vec3.transformMat4(
      vec3.create(),
      middle,
      instanceMatrix(thing),
    );
    return [atX, atY, atZ];
  }

  dispose(): void {
    this.stopped = true;
    const { gl } = this;
    gl.deleteTexture(this.mirrored);
    this.lights.dispose();
    for (const each of [
      this.shadowMap,
      this.noShadow,
      this.paving,
      this.unitShadows,
      this.waterShadows,
      this.target,
      this.occlusion,
      this.fogPass,
      this.ground,
      this.water,
      this.terrainModels,
      this.things,
      this.ghosts,
      this.helpers,
      this.ghostHelpers,
      this.kit,
      this.land,
      this.marks,
      this.circles,
      this.pathing,
      this.regions,
      this.pick,
    ])
      each?.dispose();
  }

  // What loads between two pictures is made at the texture unit in hand: the first, which every pass binds for itself.
  private rest(): void {
    this.gl.activeTexture(this.gl.TEXTURE0);
  }

  // Whether there is water that shows.
  private get wet(): boolean {
    return this.shown.layers.water && this.water.wet;
  }

  private readonly shows = ({ kind }: Batch): boolean => !kind || this.shown.layers.kinds.has(kind);

  // More of the models on the map is there. How large a circle is can go by the one it is around.
  private readonly arrived = (): void => {
    this.circled = false;
    this.asks.redraw();
  };

  // Puts boxes over those of some things that show nothing: their model is missing or draws nothing.
  private help(helpers: ModelLayer, things: ModelLayer): void {
    const bare = bareOf(things).map(helperOf);
    helpers.replace(thingBatches(bare, helpers.batches));
    void helpers.load([0, 0]);
  }

  // How far a thing's model reaches over the ground, or Classic's where that is larger; null while neither is known.
  private reachOf(thing: PlacedThing): number | null {
    const own =
      this.things.groundReachOf(keyOf(thing)) ?? this.helpers.groundReachOf(keyOf(helperOf(thing)));
    const classic = this.classic?.of(thing) ?? null;
    return own === null || classic === null ? (own ?? classic) : Math.max(own, classic);
  }

  // Lays the circles around the things chosen, of the kinds that show.
  private layCircles(): void {
    const { shown } = this;
    const circles = shown.chosen.flatMap((number): Circle[] => {
      const thing = shown.things.get(number);
      if (!thing || !shown.layers.kinds.has(thing.kind)) return [];
      // A type's own size needs no model.
      const reach = thing.circle > 0 ? null : this.reachOf(thing);
      return [{ x: thing.x, y: thing.y, across: acrossOf(thing, reach) }];
    });
    void this.classic?.bring();
    this.circles.lay(circles, (x, y) => heightAt(shown, x, y));
    this.circled = true;
  }

  // The regions, with those that are dragged where they are by now.
  private takeRegions(): void {
    const { drafts, marked, scene, terrain } = this.shown;
    const dragged = new Set(drafts.map(({ number }) => number));
    const regions = [...scene.regions.filter(({ number }) => !dragged.has(number)), ...drafts];
    const chosen = marked.filter(({ kind }) => kind === "region").map(({ number }) => number);
    this.regions.set(paintOf(regions, new Set([...chosen, ...dragged]), terrain));
  }

  private takeTerrainModels(): void {
    const { scene, terrain } = this.shown;
    const { batches } = this.terrainModels;
    // HD and Definitive Edition show no foam (seen in 3.0.1).
    const shore = this.pbr ? [] : shorePieces(terrain);
    this.terrainModels.replace([
      ...cliffBatches(scene, batches),
      ...shoreBatches(scene.water.shore, shore, batches),
    ]);
  }

  private takeThings(): void {
    const things = [...this.shown.things.values()];
    this.things.replace(thingBatches(things, this.things.batches));
    this.help(this.helpers, this.things);
    this.layDecals();
  }

  private layDecals(): void {
    this.paving.lay(pavingOf([...this.shown.things.values()]));
    this.layShadows();
  }

  // The shadows of the kinds that show; a thing that shows nothing has none (seen in 3.0.1).
  private layShadows(): void {
    if (!this.unitShadows) return;
    const { things, layers } = this.shown;
    const bare = new Set(bareOf(this.things));
    const shown = [...things.values()].filter(
      (thing) => thing.shadow && layers.kinds.has(thing.kind) && !bare.has(thing),
    );
    this.unitShadows.lay(shadowsOf(shown));
    this.waterShadows?.lay(shadowsOf(shown.filter(({ shadow }) => shadow?.onWater)));
  }

  private overlay(): Overlay {
    const { layers, terrain } = this.shown;
    return {
      grid: gridSpacing(layers.grid),
      gridColor: rgb(layers.gridColor),
      mask: pathingMask(layers.pathing),
      cells: this.pathing.texture,
      regions: layers.regions ? this.regions.made : null,
      origin: [terrain.left, terrain.bottom],
    };
  }

  // A light with no shadows: the empty map stands in, as a sampler of shadows must have one to read.
  private noSun(): Shadow {
    return { texture: this.noShadow.texture, matrix: mat4.create(), on: false };
  }

  // The sun's view of the ground, cliffs and models around the camera's target, into the shadow map, which the frame's
  // lights then read.
  private drawShadows(view: View): Shadow {
    const { layers } = this.shown;
    const map = this.shadowMap;
    if (!map || !layers.shadows || !layers.lighting) return this.noSun();
    const target: [number, number, number] = [view.x, view.y, view.z];
    // All shadows fall by the units' light, the ground's own too, which Reforged turns another way (seen in 3.0.1).
    const matrix = sunView(target, this.lights.now.units.toward, shadowReach(view.distance));
    map.begin();
    if (layers.terrain) {
      this.ground.cast(matrix);
      this.terrainModels.cast(matrix, isCliff);
    }
    this.things.cast(matrix, this.shows);
    map.end();
    return { texture: map.texture, matrix, on: true };
  }

  private async load(near: readonly [x: number, y: number]): Promise<void> {
    const start = performance.now();
    const ground = Promise.all([
      ...this.loadGround(),
      this.light(),
      this.loadRipples(),
      // The water's first frame with the ground; the rest after, so the models need not wait for them.
      this.loadWater(0, 1),
      ...this.loadDecals(),
    ]);
    // Asked for next, and there after it.
    const models = Promise.all([this.terrainModels.load(near), this.things.load(near)]);
    await ground;
    if (this.stopped) return;
    performance.measure("map ground", { start });
    this.asks.changed();
    void this.loadWater(1);
    void this.loadCircles();
    await models;
    if (this.stopped) return;
    this.loaded = true;
    performance.measure("map models", { start });
    this.asks.redraw();
    this.asks.changed();
  }

  // Loads the ground's textures that are not there yet.
  private loadGround(): Promise<unknown>[] {
    return this.ground.wanted.flatMap((path) => {
      // Beside an HD texture lie its normal map and its roughness and metal.
      const { bumps, gloss } = this.beside(path);
      const kinds: [SheetKind, string][] = [["sheet", path]];
      if (bumps && gloss) kinds.push(["bumps", bumps], ["gloss", gloss]);
      return kinds.map(async ([kind, file]) => {
        const srgb = this.pbr && kind === "sheet";
        const make: Make = (bytes, texture) => makeGroundTexture(this.gl, bytes, srgb, texture);
        const sheet = await this.texture(file, make, groundSide);
        if (sheet) this.ground.setSheet(path, sheet, kind);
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
            const texture = await this.texture(file, (bytes, texture) =>
              makeTexture(this.gl, bytes, undefined, srgb, texture),
            );
            return [kind, texture] as const;
          }),
        );
        const made = textures.filter((each): each is [DecalKind, WebGLTexture] => each[1] !== null);
        if (made.length > 0) layer?.take(path, Object.fromEntries(made));
      }),
    );
  }

  // Takes over the lights at the hour that shows, and at noon, with their environment maps.
  private light(): Promise<void> {
    const { scene, lights } = this.shown;
    return this.lights.set(scene.lights, lights ?? scene.lights, () => this.asks.redraw());
  }

  private async loadRipples(): Promise<void> {
    if (!this.pbr) return;
    const ripples = await this.texture(ripplesPath, (bytes, texture) =>
      makeTexture(this.gl, bytes, tiles, false, texture),
    );
    if (ripples) this.water.setRipples(ripples);
  }

  private async loadCircles(): Promise<void> {
    for (const [index, path] of this.circles.files.entries()) {
      const picture = await this.texture(path, (bytes) => makeTexture(this.gl, bytes));
      if (picture) this.circles.take(index, picture);
    }
  }

  // The frames of the water's texture from one to before another, one after the other.
  private async loadWater(from: number, to?: number): Promise<void> {
    const paths = this.water.framePaths(this.pbr).slice(from, to);
    for (const [index, path] of paths.entries()) {
      const frame = await this.texture(path, (bytes, texture) =>
        makeTexture(this.gl, bytes, tiles, this.pbr, texture),
      );
      if (frame) this.water.setFrame(from + index, frame);
    }
  }

  // The texture of a file, which then asks to be drawn; null for no file, one that cannot be read, or once stopped.
  private async texture(path: string, make: Make, side?: number): Promise<WebGLTexture | null> {
    if (!path) return null;
    const now: Make = (bytes, texture) => (this.stopped ? null : make(bytes, texture));
    const made = await loadTexture(this.asks, path, now, () => this.asks.redraw(), side);
    if (made) this.asks.redraw();
    return made;
  }

  private async sky(path: string): Promise<SkyMaps | null> {
    if (!path) return null;
    const make = (bytes: Uint8Array) => (this.stopped ? null : makeSky(this.gl, bytes));
    const made = await this.asks.read(path, make).catch(() => null);
    if (made) this.asks.redraw();
    return made;
  }
}
