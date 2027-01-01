/**
 * Draws a map on one WebGL2 context: the ground, the cliffs and the placed things, the water over them, and last what the
 * editor shows see-through. Textures and models load in the background, nearest the camera first; each that arrives asks for
 * the map to be drawn again. It can also draw the whole map from above into a picture, for the minimap.
 */
import { mat3, mat4, vec3 } from "gl-matrix";
import { type PlacedThing, thingRules } from "../../bridge/index.ts";
import { eye, pixelsPerUnit, towardCamera, type View, viewProjection } from "../camera.ts";
import type { Pose } from "../model/model.ts";
import { shorePieces } from "../shore.ts";
import type { Changed, Shown } from "../shown.ts";
import { edgesOf, groundAt, type Patch, wholeOf } from "../terrain.ts";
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
import { ChosenCircles } from "./chosenCircles.ts";
import { ClassicReaches } from "./classicReach.ts";
import { rgb } from "./color.ts";
import { castingPlanes, planesOf } from "./culling.ts";
import { DecalLayer, pavingOf, shadowStrength, shadowsOf } from "./decals.ts";
import { fogAt, onBlended } from "./fog.ts";
import { FogPass } from "./fogPass.ts";
import { GroundLayer } from "./ground.ts";
import { Land } from "./land.ts";
import { LayerTextures } from "./layerTextures.ts";
import type { Lighting, Shadow } from "./lighting.ts";
import { Lights, type LitBy } from "./lights.ts";
import { MarksLayer } from "./marks.ts";
import { mirroredTable } from "./mirrored.ts";
import { ModelKit } from "./modelKit.ts";
import { type Files, loadModel } from "./modelStore.ts";
import { ModelLayer, type Part } from "./models.ts";
import { Occlusion } from "./occlusion.ts";
import { gridSpacing, type Overlay, PathingTexture, paints, pathingMask } from "./overlay.ts";
import { OverlayPass } from "./overlayPass.ts";
import { PickPass } from "./pickPass.ts";
import { pictureOf, pictureView } from "./picture.ts";
import { paintOf, RegionTextures } from "./regions.ts";
import { ShadowMap, shadowed, sunView } from "./shadows.ts";
import { Target } from "./target.ts";
import { WaterLayer } from "./water.ts";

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
 * How strong what is not on the map is drawn over it: things as they would stand there, and World Editor's box over one that
 * shows nothing itself (the alpha of its ClickHelperColor).
 */
const strengths = { ghosts: 0.5, helpers: 96 / 255 };

/** The colour around the map. */
const around = [0.05, 0.05, 0.07] as const;

/** The axes of the camera that looks straight down (see `towardCamera`). */
const fromAbove = mat3.fromValues(0, 0, 1, 1, 0, 0, 0, 1, 0);

/**
 * A frame's light on the ground with another's in its place. The water's is the units' (seen in 3.0.1 in Classic), HD's and
 * Definitive Edition's with a sky of its own; its foam's is the units' in every mode (measured in 3.0.1).
 */
function litAs(surface: Lighting, by: LitBy[keyof LitBy]): Lighting {
  const { toward, color, ambient, sky, skyTurn, skyStrength, skyGain } = by;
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
  /** The terrain's own models: the cliffs, and the shore's, which give off the foam. */
  private readonly terrainModels: ModelLayer;
  private readonly things: ModelLayer;
  private readonly ghosts: ModelLayer;
  /** World Editor's box over those of the things, and of the ghosts, that show nothing themselves, to be seen and picked by. */
  private readonly helpers: ModelLayer;
  private readonly ghostHelpers: ModelLayer;
  private readonly water: WaterLayer;
  private readonly marks: MarksLayer;
  /** The selection circles around the things chosen. */
  private readonly circles: ChosenCircles;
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
  /** What paints the regions, the pathing and the grid over the ground and the cliffs then; null in Classic, where they do. */
  private readonly overlayPass: OverlayPass | null;
  /** What the layers above wait for. */
  private readonly textures: LayerTextures;
  private stopped = false;
  private loaded = false;
  /** Whether more of the things turned out to show nothing since what goes by that was made (`takeBare`). */
  private moreBare = false;
  /** What it was asked to draw and may not have all of yet. */
  private readonly coming = new Set<Promise<void>>();
  /** The lights at noon that it had last; "" before the first. */
  private noon = "";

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

    this.textures = new LayerTextures(gl, asks, pbr);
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
    this.overlayPass = pbr ? new OverlayPass(gl) : null;
    this.mirrored = pbr ? mirroredTable(gl) : null;
    this.lights = new Lights(
      gl,
      this.mirrored,
      scene.lights,
      (path) => this.textures.sky(path),
      () => this.noSun(),
    );

    this.ground = new GroundLayer(gl, land, scene.textures, pbr);
    this.water = new WaterLayer(gl, land, scene.water, pbr);
    this.marks = new MarksLayer(gl);
    const classic = (path: string, pose: Pose) => loadModel(asks, path, pose, "sd", true);
    this.circles = new ChosenCircles(
      gl,
      shown,
      (thing) => this.reachOf(thing),
      pbr ? new ClassicReaches(classic, this.arrived) : null,
    );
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
      this.moreBare = true;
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
    void this.track(this.load(near));
  }

  /** Whether the map it was made for has yet to arrive in whole. */
  get loading(): boolean {
    return !this.loaded;
  }

  /** Ends once all is there that it was asked to draw, also what an edit brought meanwhile. */
  async allLoaded(): Promise<void> {
    while (this.coming.size > 0) await Promise.allSettled(this.coming);
  }

  private track(load: Promise<void>): Promise<void> {
    this.coming.add(load);
    void load.finally(() => this.coming.delete(load));
    return load;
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
    if (part === "lights") void this.track(this.light());
    if (part === "layers" || part === "chosen") this.circles.outdate();
    if (part === "layers") {
      // The lines on the water come down to the ground without it.
      this.marks.mark(shown);
      this.layShadows();
      void Promise.all(this.loadDecals());
    }
    if (part === "pathing") this.pathing.set(shown.pathing);
    if (part === "marked") this.marks.mark(shown);
    if (part === "marked" || part === "drafts") this.takeRegions();
    if (part === "layers" || part === "outlines") this.marks.outline(shown);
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
  take(changed: Changed, near: readonly [x: number, y: number]): Promise<void> {
    return this.track(this.takeOver(changed, near));
  }

  private async takeOver(changed: Changed, near: readonly [x: number, y: number]): Promise<void> {
    const { shown } = this;
    const { ground, cliffs, things, marks, pathing } = changed;
    // What lies on tiles of some kind lies on others now.
    const tiles = ground === "all" || Boolean(ground?.tiles);
    if (ground) this.takeGround(ground);
    const floods = tiles && this.takeWater();
    // The shore goes by the tiles and the water's height.
    if (cliffs || ground) this.takeTerrainModels();
    if (ground) {
      this.terrainModels.level(ground === "all" ? wholeOf(shown.terrain) : ground.area);
    }
    if (things) this.takeThings();
    else if (tiles) this.layDecals();
    if (marks || ground) this.marks.mark(shown);
    if (marks) this.takeRegions();
    if (ground) this.marks.outline(shown);
    if (things || ground) this.circles.outdate();
    if (pathing) this.pathing.set(shown.pathing);
    this.asks.redraw();
    await Promise.all([
      ...(ground === "all" ? this.textures.ofGround(this.ground) : []),
      ...(floods ? [this.textures.ofWater(this.water, 0, 1)] : []),
      this.terrainModels.load(near),
      this.things.load(near),
      ...this.loadDecals(),
    ]);
    if (this.stopped) return;
    this.asks.changed();
    if (floods) void this.textures.ofWater(this.water, 1);
  }

  private takeGround(ground: Patch | "all"): void {
    const { shown, land } = this;
    if (ground === "all") {
      land.replace(shown.terrain);
      this.ground.setTextures(shown.scene.textures);
      this.water.look = shown.scene.water;
      if (this.waterShadows) this.waterShadows.water = shown.scene.water;
    } else {
      land.patch(ground);
      if (ground.tiles) this.ground.fill();
    }
  }

  // Has the water lie on the tiles as they are now. True for the first on the map: no picture of it was asked for before.
  private takeWater(): boolean {
    const dry = !this.water.wet;
    this.water.fill();
    return dry && this.water.wet;
  }

  /**
   * Draws the map as `view` sees it on a canvas of `width` by `height` pixels, its animations and water at `now`
   * (milliseconds, as performance.now gives them).
   */
  draw(view: View, width: number, height: number, now = 0): void {
    this.takeBare();
    const { layers, scene } = this.shown;
    const { things, ghosts, helpers, ghostHelpers, target } = this;
    const models = [this.terrainModels, things, helpers, ghosts, ghostHelpers];
    for (const layer of [...models, this.water]) layer.time = now / 1000;
    for (const layer of models) layer.camera = towardCamera(view);
    const matrix = viewProjection(view, width, height);
    const shadow = this.drawShadows(view, matrix);
    const from = eye(view);
    const fog = layers.fog && scene.fog ? fogAt(scene.fog, this.pbr, from) : null;
    const { surface, onUnits } = this.lightsFor({ fog: this.pbr ? null : fog, eye: from, shadow });

    target.begin(width, height, around);
    const { overlay } = surface;
    const paint = this.pbr && layers.terrain && overlay && paints(overlay) ? overlay : null;
    const scale = { unit: pixelsPerUnit(view, height), pixels: width * height };
    const finest = layers.wireframe ? 0 : things.shape(matrix, onUnits, this.shows, scale);
    if (paint) target.paintable(true);
    if (layers.terrain)
      this.drawTerrain(matrix, this.pbr ? { ...surface, overlay: null } : surface);
    if (paint) target.paintable(false);
    things.draw(matrix, onUnits, ["solid"], this.shows, target.faces, finest);
    if (paint) target.paintable(null);
    target.faces(false);
    const behind = this.pbr && (layers.lighting || fog || this.wet || paint) ? target : null;
    behind?.copyShape();
    if (behind && layers.lighting) this.occlusion?.draw(matrix, behind);
    if (this.wet || paint) behind?.copyColor();
    if (behind && fog) this.fogPass?.draw(matrix, behind, fog);
    if (behind && paint) this.overlayPass?.draw(matrix, behind, fog, paint);
    // What the editor draws is over the fog. Classic's water lies over it see-through, and the others' would hide it: they have
    // what is behind them from before.
    if (!this.pbr) this.marks.draw(matrix, layers);
    if (layers.water) this.drawWater(matrix, { ...surface, fog, wireframe: false }, behind);
    if (this.pbr) this.marks.draw(matrix, layers);
    this.circles.draw(matrix);
    things.draw(matrix, { ...onUnits, fog: onBlended(fog) }, ["blended"], this.shows);
    const faint = { ...onUnits, fog };
    this.drawFaint([helpers], strengths.helpers, matrix, faint, this.shows);
    this.drawFaint([ghosts, ghostHelpers], strengths.ghosts, matrix, faint);
    target.show();
    this.rest();
  }

  // The light of a frame on the ground and cliffs, and on the things.
  private lightsFor(frame: Pick<Lighting, "fog" | "eye" | "shadow">): {
    surface: Lighting;
    onUnits: Lighting;
  } {
    const { layers, scene } = this.shown;
    const { terrain, units } = this.lights.now;
    // Without light, to work on it, all of the map shows.
    const dark = { ...this.land.dark, outside: layers.lighting, faint: scene.faintOutside };
    const alike = { ...frame, unlit: !layers.lighting, wireframe: layers.wireframe };
    const shadows = layers.shadows && !this.pbr;
    return {
      surface: { ...terrain, ...alike, dark: { ...dark, shadows }, overlay: this.overlay() },
      onUnits: { ...units, ...alike, dark: { ...dark, shadows: false } },
    };
  }

  // The ground and cliffs with what lies on them.
  private drawTerrain(matrix: mat4, light: Lighting): void {
    const { layers } = this.shown;
    const { faces } = this.target;
    this.ground.draw(matrix, light);
    this.terrainModels.draw(matrix, light, everyPart, isCliff, faces);
    faces(false);
    if (layers.kinds.has("unit")) this.paving.draw(matrix, light);
    if (layers.shadows) this.unitShadows?.draw(matrix, light);
  }

  // The water over them, with the shadows on it and its foam.
  private drawWater(matrix: mat4, surface: Lighting, behind: Target | null): void {
    const { water, units } = this.lights.now;
    const light = litAs(surface, water);
    this.water.draw(matrix, light, behind);
    if (this.shown.layers.shadows) this.waterShadows?.draw(matrix, light);
    this.terrainModels.draw(matrix, litAs(surface, units), ["blended"], isShore);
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
    this.takeBare();
    const { gl } = this;
    const matrix = viewProjection(view, width, height);
    const { terrain, units } = this.lights.now;
    // The last picture may have been another view's, as the minimap's is.
    for (const layer of [this.terrainModels, this.things, this.helpers])
      layer.camera = towardCamera(view);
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
   * water, doodads and destructables, whatever the layers show or the user hides, but nothing that World Editor alone would. It is noon on it,
   * whatever hour the view shows. It draws what has loaded so far (`allLoaded`), and casts no shadows.
   * Null when the graphics card is lost meanwhile.
   */
  async picture(size: number): Promise<ImageData | null> {
    this.takeBare();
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
    this.water.draw(view.matrix, litAs(surface, noon.water), behind);
    this.things.draw(view.matrix, unitLight, ["blended"], lasting);
    const pixels = target.pixels();
    target.dispose();
    this.rest();
    const drawn = await pixels;
    return drawn && pictureOf(drawn, size);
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
    this.textures.stop();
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
      this.overlayPass,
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

  private readonly shows = ({ kind, hidden }: Batch): boolean =>
    !kind || (!hidden && this.shown.layers.kinds.has(kind));

  // More of the models on the map is there. How large a circle is can go by the one it is around.
  private readonly arrived = (): void => {
    this.circles.outdate();
    this.asks.redraw();
  };

  // Puts boxes over those of some things that show nothing: their model is missing or draws nothing.
  private help(helpers: ModelLayer, things: ModelLayer): void {
    const bare = bareOf(things).map(helperOf);
    helpers.replace(thingBatches(bare, helpers.batches, this.shown.hidden));
    void helpers.load([0, 0]);
  }

  // The things that show nothing get their boxes and lose their shadows before the next picture, and not for each model that is
  // missing: a map can have hundreds of those, and this goes over all of the things.
  private takeBare(): void {
    if (!this.moreBare) return;
    this.moreBare = false;
    this.help(this.helpers, this.things);
    this.layShadows();
  }

  // How far a thing's model reaches over the ground, or the box over it; null while that is not known.
  private reachOf(thing: PlacedThing): number | null {
    return (
      this.things.groundReachOf(keyOf(thing)) ?? this.helpers.groundReachOf(keyOf(helperOf(thing)))
    );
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
    this.terrainModels.replace([
      ...cliffBatches(scene, batches),
      ...shoreBatches(scene.water.shore, shorePieces(terrain), batches),
    ]);
  }

  private takeThings(): void {
    const { things, hidden } = this.shown;
    this.things.replace(thingBatches([...things.values()], this.things.batches, hidden));
    this.help(this.helpers, this.things);
    this.layDecals();
  }

  private layDecals(): void {
    const { things, hidden } = this.shown;
    this.paving.lay(pavingOf([...things.values()].filter(({ number }) => !hidden.has(number))));
    this.layShadows();
  }

  // The shadows of the things that show; one whose model shows nothing has none (seen in 3.0.1).
  private layShadows(): void {
    if (!this.unitShadows) return;
    const { things, hidden, layers } = this.shown;
    const bare = new Set(bareOf(this.things));
    const shown = [...things.values()].filter(
      (thing) =>
        thing.shadow &&
        layers.kinds.has(thing.kind) &&
        !hidden.has(thing.number) &&
        !bare.has(thing),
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

  // The sun's view of the ground, cliffs and models around what the camera looks at, into the shadow map, which the frame's
  // lights then read: of the models those whose shadow may fall on what the camera sees by `seen`.
  private drawShadows(view: View, seen: mat4): Shadow {
    const { layers, terrain } = this.shown;
    const map = this.shadowMap;
    if (!map || !layers.shadows || !layers.lighting) return this.noSun();
    // All shadows fall by the units' light, the ground's own too, which Reforged turns another way (seen in 3.0.1).
    const { toward } = this.lights.now.units;
    const { middle, reach } = shadowed(view, groundAt(terrain, view.x, view.y), edgesOf(terrain));
    const matrix = sunView(middle, toward, reach);
    // Nothing shows that is further under the ground than the lowest of it, where there is any.
    const floor = layers.terrain ? [0, 0, 1, 128 - this.land.lowest] : [];
    const camera = Float32Array.from([...planesOf(seen), ...floor]);
    const casting = castingPlanes(camera, toward, map.blur(reach));
    const sides = Float32Array.from([...planesOf(matrix), ...casting]);
    map.begin();
    if (layers.terrain) {
      this.ground.cast(matrix);
      this.terrainModels.cast(matrix, sides, isCliff);
    }
    this.things.cast(matrix, sides, this.shows);
    map.end();
    return { texture: map.texture, matrix, on: true };
  }

  private async load(near: readonly [x: number, y: number]): Promise<void> {
    const start = performance.now();
    const ground = Promise.all([
      ...this.textures.ofGround(this.ground),
      this.light(),
      this.textures.ripples(this.water),
      // The water's first frame with the ground; the rest after, so the models need not wait for them.
      this.textures.ofWater(this.water, 0, 1),
      ...this.loadDecals(),
    ]);
    // Asked for next, and there after it.
    const models = Promise.all([this.terrainModels.load(near), this.things.load(near)]);
    await ground;
    if (this.stopped) return;
    performance.measure("map ground", { start });
    this.asks.changed();
    void this.textures.ofWater(this.water, 1);
    void this.textures.ofCircles(this.circles.layer);
    await models;
    if (this.stopped) return;
    this.loaded = true;
    performance.measure("map models", { start });
    this.asks.redraw();
    this.asks.changed();
  }

  // Loads what lies on the ground and is not loaded yet.
  private loadDecals(): Promise<void>[] {
    return [this.paving, this.unitShadows, this.waterShadows].flatMap((layer) =>
      layer ? this.textures.ofDecals(layer) : [],
    );
  }

  // Takes over the lights at the hour that shows, and at noon, with their environment maps.
  private async light(): Promise<void> {
    const { scene, lights } = this.shown;
    const [before, noon] = [this.noon, JSON.stringify(scene.lights)];
    this.noon = noon;
    await this.lights.set(scene.lights, lights ?? scene.lights, () => this.asks.redraw());
    // The picture from above has the light at noon, whatever hour shows.
    if (before && before !== noon && !this.stopped) this.asks.changed();
  }
}
