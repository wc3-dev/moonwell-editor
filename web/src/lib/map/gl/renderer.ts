/**
 * Draws a map scene on one WebGL2 context: the ground, the cliffs, the placed things and their markers, then the water
 * over them, the selection's rings and the things about to be placed last. Textures and models load in the background,
 * nearest the camera first; each that arrives asks for the scene to be drawn again. It can also draw the whole map from
 * above into a picture, for the minimap.
 */
import { mat4 } from "gl-matrix";
import { eye, matrices, type View } from "../camera.ts";
import { byModel } from "../models.ts";
import { colourToNumber } from "../picking.ts";
import {
  groundAt,
  type MapSceneView,
  type PlacedThing,
  type Terrain,
  type ThingKind,
} from "../scene.ts";
import { type Batch, cliffBatches, thingBatches } from "./batches.ts";
import { GroundLayer } from "./ground.ts";
import { type Lighting, lighting, type Shadow } from "./lighting.ts";
import { MarkerLayer } from "./markers.ts";
import { MarksLayer } from "./marks.ts";
import { gridSpacing, type Overlay, PathingTexture, pathingMask } from "./overlay.ts";
import { flipRows, pictureView } from "./picture.ts";
import { RingLayer, ringTriangles } from "./rings.ts";
import { ShadowMap, shadowReach, sunView } from "./shadows.ts";
import { makeGroundTexture, makeTexture } from "./textures.ts";
import { ModelLayer } from "./things.ts";
import { UnitShadowLayer } from "./unitShadows.ts";
import { ripplesPath, WaterLayer } from "./water.ts";

/** The grid's lines: every 512, 128 or 32 units. */
export type GridSize = "none" | "large" | "medium" | "small";

/** Which pathing is painted on the ground. */
export type PathingView = "none" | "ground" | "naval";

/** Which layers show, and how (World Editor's View menu). */
export type Layers = {
  kinds: ReadonlySet<ThingKind>;
  regions: boolean;
  cameras: boolean;
  /** The ground and cliffs. */
  terrain: boolean;
  water: boolean;
  /** The sun's cast shadows (HD and Definitive Edition), the baked and unit shadow pictures (Classic). */
  shadows: boolean;
  /** Off: textures at full brightness, unlit. */
  lighting: boolean;
  /** Ground, cliffs and models as lines. */
  wireframe: boolean;
  fog: boolean;
  /** The camera bounds and playable area outlines. */
  bounds: boolean;
  grid: GridSize;
  pathing: PathingView;
};

/** The map as it is: every part shown, no grid, pathing, bounds, fog or wireframe. */
export const allLayers: Layers = {
  kinds: new Set<ThingKind>(["Unit", "Item", "StartLocation", "Destructable", "Doodad"]),
  regions: true,
  cameras: true,
  terrain: true,
  water: true,
  shadows: true,
  lighting: true,
  wireframe: false,
  fog: false,
  bounds: false,
  grid: "none",
  pathing: "none",
};

/** A rectangle on the map, in world units. */
export type Rect = { left: number; bottom: number; right: number; top: number };

/**
 * One byte per 32-unit cell, row 0 at the bottom, as war3map.wpm: 0x02 not walkable, 0x04 not flyable, 0x08 not
 * buildable, 0x20 blight, 0x40 not floatable.
 */
export type PathingCells = { columns: number; rows: number; cells: Uint8Array };

/** World Editor's terrain fog. Style 0 is linear, 1 exponential, 2 exponential squared; the colour 0xRRGGBB. */
export type Fog = { style: number; start: number; end: number; density: number; colour: number };

/** A selection ring's radius for a thing without a model, and the least and most any ring has. */
const ring = { marker: 40, least: 28, most: 640 };

/** The hidden picture the pick pass draws into: a colour a pixel and the depth. */
type PickTarget = {
  frame: WebGLFramebuffer;
  colour: WebGLRenderbuffer;
  depth: WebGLRenderbuffer;
  width: number;
  height: number;
};

export class MapRenderer {
  private readonly ground: GroundLayer;
  private readonly water: WaterLayer;
  private cliffs: ModelLayer;
  private readonly things: ModelLayer;
  private readonly markers: MarkerLayer;
  private readonly highlight: MarkerLayer;
  private readonly marks: MarksLayer;
  /** The things drawn as markers: those without a model, and those whose model draws nothing. */
  private marked: PlacedThing[];
  /** The tileset's terrain light (ground and cliffs) and unit light (things) at noon. */
  private readonly terrainLight: Lighting;
  private readonly unitLight: Lighting;
  /** The sun's shadow map (HD and Definitive Edition), and the empty one that stands in while it is drawn. */
  private readonly shadowMap: ShadowMap | null;
  private readonly noShadow: ShadowMap;
  /** Classic's unit shadow pictures; null in HD and Definitive Edition, which cast shadows instead. */
  private readonly unitShadows: UnitShadowLayer | null;
  private layers: Layers = allLayers;
  private readonly pathing: PathingTexture;
  private fog: Fog | null = null;
  private readonly rings: RingLayer;
  private selection: readonly PlacedThing[] = [];
  /** Whether the rings must be laid again before they are next drawn (the selection, a model or the ground changed). */
  private ringsStale = false;
  /** The things about to be placed, drawn with the placed things' models; none when there are none. */
  private readonly ghosts: ModelLayer;
  private readonly ghostMarkers: MarkerLayer;
  private ghost: readonly PlacedThing[] = [];
  /** The ghost things whose model cannot be drawn, by model batch. */
  private readonly ghostless = new Set<string>();
  private pickTarget: PickTarget | null = null;
  private stopped = false;

  constructor(
    private readonly gl: WebGL2RenderingContext,
    public scene: MapSceneView,
    readonly terrain: Terrain,
    /** The asset host's URL of a game or map file. */
    private readonly url: (path: string) => string,
    /** Asks for the scene to be drawn again (a texture or model arrived). */
    private readonly changed: () => void,
    /** Told when the ground's textures, and then the models, have all arrived (or failed), with how long they took. */
    private readonly loaded: (what: "ground" | "models", milliseconds: number) => void = () => {},
    /** Where the camera starts: the models nearest it load first. */
    near: [number, number] = [0, 0],
  ) {
    gl.enable(gl.DEPTH_TEST);
    gl.depthFunc(gl.LEQUAL);
    gl.clearColor(0.05, 0.05, 0.07, 1);
    this.terrainLight = lighting(scene.lights.terrain, scene.lights.sky, "terrain");
    this.unitLight = lighting(scene.lights.units, scene.lights.sky, "units");
    this.noShadow = new ShadowMap(gl, 1);
    this.shadowMap = this.terrainLight.pbr ? new ShadowMap(gl, 4096) : null;
    const none: Shadow = { texture: this.noShadow.texture, matrix: mat4.create(), on: false };
    this.terrainLight.shadow = none;
    this.unitLight.shadow = none;
    this.unitShadows = this.terrainLight.pbr
      ? null
      : new UnitShadowLayer(gl, scene.things, terrain);
    this.ground = new GroundLayer(gl, terrain, scene.textures);
    this.water = new WaterLayer(gl, terrain, scene.water);
    this.marked = scene.things.filter((thing) => !thing.model);
    this.markers = new MarkerLayer(gl);
    this.markers.mark(this.marked);
    this.highlight = new MarkerLayer(gl);
    this.marks = new MarksLayer(gl, terrain, scene.regions, scene.cameras);
    this.pathing = new PathingTexture(gl);
    this.rings = new RingLayer(gl);
    this.ghostMarkers = new MarkerLayer(gl);
    const failed = (batch: Batch) => {
      const numbers = new Set(batch.numbers);
      this.marked.push(...scene.things.filter((thing) => numbers.has(thing.number)));
      this.markShown();
      changed();
    };
    this.cliffs = new ModelLayer(gl, terrain, cliffBatches(scene, terrain), url, changed, () => {});
    // A model that arrives may change a ring's size.
    const arrived = () => {
      this.ringsStale = true;
      changed();
    };
    this.things = new ModelLayer(gl, terrain, thingBatches(scene.things), url, arrived, failed);
    this.ghosts = new ModelLayer(
      gl,
      terrain,
      [],
      url,
      changed,
      (batch) => {
        this.ghostless.add(batch.key);
        this.markGhosts();
        changed();
      },
      this.things,
    );
    void this.load(near);
  }

  /** Whether anything moves (an animation, the water), so the scene must be drawn again each frame. */
  get moving(): boolean {
    return (
      this.things.moving ||
      (this.layers.terrain && this.cliffs.moving) ||
      (this.layers.water && this.water.moving) ||
      (this.ghost.length > 0 && this.ghosts.moving)
    );
  }

  /**
   * Draws the scene as `view` sees it on a canvas of `width` by `height` pixels, its animations and water at `now`
   * (milliseconds, as performance.now gives them).
   */
  draw(view: View, width: number, height: number, now = 0): void {
    const { gl, layers } = this;
    const seconds = now / 1000;
    this.things.time = seconds;
    this.ghosts.time = seconds;
    this.cliffs.time = seconds;
    this.water.time = seconds;
    this.layRings();
    const sun = this.drawShadows(view);
    gl.bindFramebuffer(gl.FRAMEBUFFER, null);
    gl.viewport(0, 0, width, height);
    gl.clearColor(0.05, 0.05, 0.07, 1);
    gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT);
    const viewProjection = this.viewProjection(view, width, height);
    const from = eye(view);
    const fog = layers.fog && this.fog ? { ...this.fog, eye: from } : null;
    const frame = {
      unlit: !layers.lighting,
      fog,
      shadow: sun ?? this.terrainLight.shadow,
    };
    const overlay: Overlay = {
      grid: gridSpacing(layers.grid),
      mask: pathingMask(layers.pathing),
      cells: this.pathing.texture,
      origin: [this.terrain.left, this.terrain.bottom],
    };
    const surface: Lighting = {
      ...this.terrainLight,
      ...frame,
      baked: layers.shadows && !this.terrainLight.pbr ? this.ground.baked : null,
      overlay,
      wireframe: layers.wireframe,
    };
    const unitLight: Lighting = { ...this.unitLight, ...frame, wireframe: layers.wireframe };
    if (layers.terrain) {
      this.ground.draw(viewProjection, surface);
      this.cliffs.draw(viewProjection, surface);
      if (layers.shadows && layers.kinds.has("Unit")) this.unitShadows?.draw(viewProjection, fog);
    }
    this.things.draw(viewProjection, unitLight, false, this.shown);
    this.markers.draw(viewProjection);
    this.marks.draw(viewProjection, layers.regions, layers.cameras, layers.bounds);
    if (layers.water) {
      this.water.draw(viewProjection, { ...surface, wireframe: false }, from);
    }
    this.rings.draw(viewProjection);
    if (this.ghost.length > 0) {
      this.ghosts.draw(viewProjection, unitLight, false, undefined, true);
      this.ghostMarkers.draw(viewProjection);
    }
    gl.disable(gl.DEPTH_TEST);
    this.highlight.draw(viewProjection);
    gl.enable(gl.DEPTH_TEST);
  }

  /**
   * The number of the placed thing drawn at pixel `px`, `py` (from the canvas's top left), 0 for none: the things and
   * markers drawn again into a hidden picture, each in its number's colour, behind the ground and cliffs while those
   * show.
   */
  pickAt(view: View, width: number, height: number, px: number, py: number): number {
    const { gl } = this;
    const target = this.target(width, height);
    gl.bindFramebuffer(gl.FRAMEBUFFER, target.frame);
    gl.viewport(0, 0, width, height);
    gl.clearColor(0, 0, 0, 0);
    gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT);
    const viewProjection = this.viewProjection(view, width, height);
    // The ground and cliffs only hide what is behind them.
    if (this.layers.terrain) {
      gl.colorMask(false, false, false, false);
      this.ground.draw(viewProjection, this.terrainLight);
      this.cliffs.draw(viewProjection, this.terrainLight);
      gl.colorMask(true, true, true, true);
    }
    gl.disable(gl.BLEND);
    this.things.draw(viewProjection, this.unitLight, true, this.shown);
    this.markers.draw(viewProjection, true);
    const pixel = new Uint8Array(4);
    gl.readPixels(
      Math.floor(px),
      height - 1 - Math.floor(py),
      1,
      1,
      gl.RGBA,
      gl.UNSIGNED_BYTE,
      pixel,
    );
    gl.bindFramebuffer(gl.FRAMEBUFFER, null);
    return colourToNumber(pixel[0] ?? 0, pixel[1] ?? 0, pixel[2] ?? 0, pixel[3] ?? 0);
  }

  /**
   * The whole map from straight above, `size` by `size` pixels, north up and letterboxed in black: ground, cliffs,
   * water, doodads and destructables, whatever the layers show. It draws what has loaded so far (see `loaded`), and
   * casts no shadows.
   */
  picture(size: number): ImageData {
    const { gl, terrain } = this;
    const view = pictureView(
      terrain.left,
      terrain.bottom,
      Math.max(terrain.columns - 1, 1) * 128,
      Math.max(terrain.rows - 1, 1) * 128,
      size,
    );
    // Drawn with several samples a pixel, then resolved into a picture that can be read.
    const drawn = gl.createFramebuffer();
    const resolved = gl.createFramebuffer();
    const buffers = [gl.createRenderbuffer(), gl.createRenderbuffer(), gl.createRenderbuffer()];
    const [colour = null, depth = null, plain = null] = buffers;
    const samples = Math.min(4, gl.getParameter(gl.MAX_SAMPLES) as number);
    for (const [buffer, format, count] of [
      [colour, gl.RGBA8, samples],
      [depth, gl.DEPTH_COMPONENT24, samples],
      [plain, gl.RGBA8, 0],
    ] as const) {
      gl.bindRenderbuffer(gl.RENDERBUFFER, buffer);
      gl.renderbufferStorageMultisample(gl.RENDERBUFFER, count, format, size, size);
    }
    gl.bindFramebuffer(gl.FRAMEBUFFER, drawn);
    gl.framebufferRenderbuffer(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.RENDERBUFFER, colour);
    gl.framebufferRenderbuffer(gl.FRAMEBUFFER, gl.DEPTH_ATTACHMENT, gl.RENDERBUFFER, depth);
    gl.viewport(0, 0, size, size);
    gl.clearColor(0, 0, 0, 1);
    gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT);
    gl.viewport(view.x, view.y, view.width, view.height);
    const still = { shadow: this.noSun(), overlay: null, fog: null };
    const baked = this.terrainLight.pbr ? null : this.ground.baked;
    const surface = { ...this.terrainLight, ...still, baked };
    this.ground.draw(view.matrix, surface);
    this.cliffs.draw(view.matrix, surface);
    this.things.draw(
      view.matrix,
      { ...this.unitLight, ...still },
      false,
      (batch) => batch.kind === "Doodad" || batch.kind === "Destructable",
    );
    this.water.draw(view.matrix, surface, view.eye);
    gl.bindFramebuffer(gl.READ_FRAMEBUFFER, drawn);
    gl.bindFramebuffer(gl.DRAW_FRAMEBUFFER, resolved);
    gl.framebufferRenderbuffer(gl.DRAW_FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.RENDERBUFFER, plain);
    gl.blitFramebuffer(0, 0, size, size, 0, 0, size, size, gl.COLOR_BUFFER_BIT, gl.NEAREST);
    gl.bindFramebuffer(gl.FRAMEBUFFER, resolved);
    const pixels = new Uint8Array(size * size * 4);
    gl.readPixels(0, 0, size, size, gl.RGBA, gl.UNSIGNED_BYTE, pixels);
    gl.bindFramebuffer(gl.FRAMEBUFFER, null);
    for (const buffer of buffers) gl.deleteRenderbuffer(buffer);
    gl.deleteFramebuffer(drawn);
    gl.deleteFramebuffer(resolved);
    // Water and models leave see-through alpha behind; the picture is solid.
    for (let at = 3; at < pixels.length; at += 4) pixels[at] = 255;
    return new ImageData(flipRows(pixels, size), size, size);
  }

  /** Paints these cells' pathing when the layers ask for it; null for none. */
  setPathing(cells: PathingCells | null): void {
    this.pathing.set(cells);
    this.changed();
  }

  /** Writes a rectangle of the pathing's cells, `bytes` row by row from its bottom, after an edit changed them. */
  patchPathing(
    column: number,
    row: number,
    columns: number,
    rows: number,
    bytes: Uint8Array,
  ): void {
    this.pathing.patch(column, row, columns, rows, bytes);
    this.changed();
  }

  /** Outlines the playable area and the camera bounds when the layers ask for it; null for one not known. */
  setBounds(playable: Rect | null, camera: Rect | null): void {
    this.marks.setBounds(playable, camera);
    this.changed();
  }

  /** The map's fog, drawn when the layers ask for it; null for none. */
  setFog(fog: Fog | null): void {
    this.fog = fog;
    this.changed();
  }

  /** Draws a ring on the ground round each of these things, in place of those round any selected before. */
  setSelection(things: readonly PlacedThing[]): void {
    this.selection = [...things];
    this.ringsStale = true;
    this.changed();
  }

  /**
   * Draws `things` half transparent, as about to be placed; null for none. Cheap to call on every mouse move: while the
   * same models stay, they are only moved.
   */
  setGhost(things: readonly PlacedThing[] | null): void {
    this.ghost = things ? [...things] : [];
    if (this.ghost.length > 0) {
      const batches = thingBatches(this.ghost);
      const near: [number, number] = [this.ghost[0]?.x ?? 0, this.ghost[0]?.y ?? 0];
      if (!this.ghosts.move(batches)) void this.ghosts.replace(batches, near).then(this.changed);
    }
    this.markGhosts();
    this.changed();
  }

  /** Shows only these layers. */
  setLayers(layers: Layers): void {
    this.layers = layers;
    this.ringsStale = true;
    this.markShown();
    this.changed();
  }

  /** Draws a white diamond over each of these things (the one under the mouse, the one selected). */
  setHighlight(things: readonly PlacedThing[]): void {
    this.highlight.mark(things, [1, 1, 1]);
    this.changed();
  }

  /** Draws the terrain as it is now, after an edit changed its corners (see patchTerrain). */
  terrainChanged(): void {
    this.ground.refresh();
    this.cliffs.refresh();
    this.water.refresh();
    this.marks.refresh();
    this.ringsStale = true;
    // Classic's shadows lie at the ground's height under each unit.
    this.unitShadows?.place(this.scene.things, this.terrain);
    this.changed();
  }

  /** Draws `pieces` as the cliff and ramp models, after a cliff or water stroke changed them; those near `near` load first. */
  setCliffs(pieces: MapSceneView["cliffs"], near: [number, number]): void {
    void this.cliffs
      .replace(cliffBatches({ ...this.scene, cliffs: pieces }, this.terrain), near)
      .then(this.changed);
    this.changed();
  }

  /** Draws `regions` and `cameras`, after a change to one. */
  setMarks(regions: MapSceneView["regions"], cameras: MapSceneView["cameras"]): void {
    this.scene = { ...this.scene, regions: [...regions], cameras: [...cameras] };
    this.marks.setMarks(regions, cameras);
    this.changed();
  }

  /** Draws `things` as the placed things, after a change to one; those near `near` load first. */
  setThings(things: readonly PlacedThing[], near: [number, number]): void {
    this.scene = { ...this.scene, things: [...things] };
    this.ringsStale = true;
    this.marked = things.filter((thing) => !thing.model);
    this.markShown();
    this.unitShadows?.place(things, this.terrain);
    void Promise.all(this.loadUnitShadows());
    void this.things.replace(thingBatches(things), near).then(this.changed);
    this.changed();
  }

  /** Draws a terrain brush's outline on the ground; null for none. */
  setBrush(outline: readonly [number, number][] | null): void {
    this.marks.setBrush(outline);
    this.changed();
  }

  /** Draws the region or camera whose trigger name is `ref` white. */
  selectMark(ref: string | null): void {
    this.marks.select(ref);
    this.changed();
  }

  dispose(): void {
    this.stopped = true;
    this.shadowMap?.dispose();
    this.noShadow.dispose();
    this.unitShadows?.dispose();
    this.ground.dispose();
    this.water.dispose();
    this.cliffs.dispose();
    this.things.dispose();
    this.markers.dispose();
    this.highlight.dispose();
    this.marks.dispose();
    this.pathing.dispose();
    this.rings.dispose();
    this.ghosts.dispose();
    this.ghostMarkers.dispose();
    const target = this.pickTarget;
    if (target) {
      this.gl.deleteFramebuffer(target.frame);
      this.gl.deleteRenderbuffer(target.colour);
      this.gl.deleteRenderbuffer(target.depth);
    }
  }

  private readonly shown = (batch: Batch): boolean =>
    !batch.kind || this.layers.kinds.has(batch.kind);

  private markShown(): void {
    this.markers.mark(this.marked.filter((thing) => this.layers.kinds.has(thing.kind)));
  }

  private markGhosts(): void {
    const bare = this.ghost.filter((thing) => !thing.model);
    for (const [key, group] of byModel(this.ghost)) {
      if (this.ghostless.has(key)) bare.push(...group);
    }
    this.ghostMarkers.mark(bare);
  }

  // The selection's rings on the ground (or the water over it), if anything they depend on has changed.
  private layRings(): void {
    if (!this.ringsStale) return;
    this.ringsStale = false;
    const { terrain } = this;
    const on = (x: number, y: number) => {
      const ground = groundAt(terrain, x, y);
      if (!this.layers.water) return ground;
      // The water's surface at the nearest corner; NaN, no water, leaves the ground.
      const column = Math.round((x - terrain.left) / 128);
      const row = Math.round((y - terrain.bottom) / 128);
      const water = terrain.water[row * terrain.columns + column] ?? Number.NaN;
      return Number.isNaN(water) ? ground : Math.max(water, ground);
    };
    const triangles: number[] = [];
    const lay = (thing: PlacedThing, model: number | null) => {
      const scale = Math.max(thing.scaleX, thing.scaleY);
      // A little inside the model's farthest corner, which is mostly a weapon or a branch.
      const radius = model === null ? ring.marker : model * scale * 0.65;
      const clamped = Math.min(Math.max(radius, ring.least), ring.most);
      ringTriangles(thing.x, thing.y, clamped, on, triangles);
    };
    const shown = this.selection.filter((thing) => this.layers.kinds.has(thing.kind));
    for (const thing of shown) if (!thing.model) lay(thing, null);
    for (const [key, group] of byModel(shown)) {
      const radius = this.things.radius(key);
      for (const thing of group) lay(thing, radius);
    }
    this.rings.set(triangles);
  }

  // A light with no shadows: the empty map stands in, as a sampler of shadows must have one to read.
  private noSun(): Shadow {
    return { texture: this.noShadow.texture, matrix: mat4.create(), on: false };
  }

  // The sun's view of the ground, cliffs and models around the camera's target, into the shadow map, which the frame's
  // lights then read; null when nothing casts. Drawn with the empty map bound, so the map is not read while it is drawn.
  private drawShadows(view: View): Shadow | null {
    const map = this.shadowMap;
    if (!map || !this.layers.shadows || !this.layers.lighting) return null;
    const matrix = sunView(
      [view.x, view.y, view.z],
      this.terrainLight.toward,
      shadowReach(view.distance),
    );
    const none: Shadow = { texture: this.noShadow.texture, matrix, on: false };
    const terrainLight = { ...this.terrainLight, shadow: none };
    const unitLight = { ...this.unitLight, shadow: none };
    map.begin();
    if (this.layers.terrain) {
      this.ground.draw(matrix, terrainLight);
      this.cliffs.draw(matrix, terrainLight);
    }
    this.things.draw(matrix, unitLight, false, this.shown);
    map.end();
    return { texture: map.texture, matrix, on: true };
  }

  // One frame of the water texture, if the view draws it.
  private async loadWaterFrame(index: number): Promise<void> {
    const path = this.water.framePaths(this.terrainLight.pbr)[index];
    if (!path) return;
    const data = await this.bytes(path);
    const frame = data && !this.stopped ? makeTexture(this.gl, data, true) : null;
    if (!frame) return;
    this.water.setFrame(index, frame);
    if (index === 0) this.changed();
  }

  private viewProjection(view: View, width: number, height: number): mat4 {
    const { view: look, projection } = matrices(view, width, height);
    return mat4.multiply(mat4.create(), projection, look);
  }

  // The pick pass's hidden picture, made again when the canvas changes size.
  private target(width: number, height: number): PickTarget {
    const { gl } = this;
    const known = this.pickTarget;
    if (known && known.width === width && known.height === height) return known;
    if (known) {
      gl.deleteFramebuffer(known.frame);
      gl.deleteRenderbuffer(known.colour);
      gl.deleteRenderbuffer(known.depth);
    }
    const frame = gl.createFramebuffer();
    const colour = gl.createRenderbuffer();
    const depth = gl.createRenderbuffer();
    gl.bindRenderbuffer(gl.RENDERBUFFER, colour);
    gl.renderbufferStorage(gl.RENDERBUFFER, gl.RGBA8, width, height);
    gl.bindRenderbuffer(gl.RENDERBUFFER, depth);
    gl.renderbufferStorage(gl.RENDERBUFFER, gl.DEPTH_COMPONENT24, width, height);
    gl.bindFramebuffer(gl.FRAMEBUFFER, frame);
    gl.framebufferRenderbuffer(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.RENDERBUFFER, colour);
    gl.framebufferRenderbuffer(gl.FRAMEBUFFER, gl.DEPTH_ATTACHMENT, gl.RENDERBUFFER, depth);
    gl.bindFramebuffer(gl.FRAMEBUFFER, null);
    this.pickTarget = { frame, colour, depth, width, height };
    return this.pickTarget;
  }

  /** Loads the unit shadows' pictures not loaded yet (Classic's). */
  private loadUnitShadows(): Promise<void>[] {
    return (this.unitShadows?.wanted ?? []).map(async (path) => {
      const data = await this.bytes(path);
      const picture = data && !this.stopped ? makeTexture(this.gl, data) : null;
      if (picture) {
        this.unitShadows?.setPicture(path, picture);
        this.changed();
      }
    });
  }

  private async load(near: [number, number]): Promise<void> {
    const started = performance.now();
    await Promise.all([
      ...this.ground.wanted.map(async (texture, index) => {
        const data = await this.bytes(texture.path);
        if (!data || this.stopped) return;
        const sheet = makeGroundTexture(this.gl, data);
        if (!sheet) return;
        this.ground.setSheet(index, sheet);
        this.changed();
      }),
      // The water's first frame with the ground; the rest after, so the models need not wait for them.
      this.loadWaterFrame(0),
      ...this.loadUnitShadows(),
      (async () => {
        if (!this.terrainLight.pbr) return;
        const data = await this.bytes(ripplesPath);
        const ripples = data && !this.stopped ? makeTexture(this.gl, data, true) : null;
        if (ripples) {
          this.water.setRipples(ripples);
          this.changed();
        }
      })(),
    ]);
    if (this.stopped) return;
    this.loaded("ground", performance.now() - started);
    void (async () => {
      const count = this.water.framePaths(this.terrainLight.pbr).length;
      for (let index = 1; index < count && !this.stopped; index++) await this.loadWaterFrame(index);
    })();
    await Promise.all([this.cliffs.load(near), this.things.load(near)]);
    if (!this.stopped) this.loaded("models", performance.now() - started);
  }

  private async bytes(path: string): Promise<ArrayBuffer | null> {
    if (!path) return null;
    try {
      const response = await fetch(this.url(path));
      return response.ok ? await response.arrayBuffer() : null;
    } catch {
      return null;
    }
  }
}
