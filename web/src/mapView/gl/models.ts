/**
 * Draws models: each batch's copies in one instanced draw a layer of a geoset. What is solid comes first, a geoset's layers
 * over one another; what blends goes over it after, with the depth left alone. A cliff's vertices stand on the ground
 * beneath them: each is raised by the height (without cliff levels) blended from the four corners of the tile it falls in,
 * as the ground is, so the model meets the ground beside it without a gap, and lit without a seam to it or to the next cliff
 * (cliffNormals.ts). Models load in the background, nearest the camera first; a model that is missing, cannot be read or
 * draws nothing is told to `failed`, and its things become markers. Each layer of models is lit by the light it is
 * given: the cliffs by the tileset's terrain light, the things by its unit light.
 */
import { mat3, type mat4 } from "gl-matrix";
import { isSparse } from "../model/animation.ts";
import { mapPaths, texturePaths } from "../model/files.ts";
import { blends, type LayerTexture, teamColorId, teamGlowId } from "../model/layers.ts";
import {
  type MapGeoset,
  type MapLayer,
  type ModelLink,
  ownGeosets,
  pageAt,
} from "../model/model.ts";
import type { Terrain } from "../terrain.ts";
import { type Batch, instanceFloats, linkedBatch } from "./batches.ts";
import { cliffNormals, hardEdged } from "./cliffNormals.ts";
import { modelReach, reliefReach, seen } from "./culling.ts";
import { type Lighting, setLighting } from "./lighting.ts";
import {
  modelFragment,
  modelUniforms,
  modelUnits,
  modelVertex,
  normalsAcross,
  paints,
} from "./modelShader.ts";
import { ModelStore, type StoredModel, vertexArray } from "./modelStore.ts";
import { floatTexture, plainTexture, program } from "./program.ts";
import { lineIndices } from "./wire.ts";

/** The picture of the glow in the team's colour, player 1's; every player's has its shape. */
const glowPath = "ReplaceableTextures\\TeamGlow\\TeamGlow00.blp";

/** A layer on the card: its textures, null for a map it does not have. */
type DrawnLayer = {
  layer: MapLayer;
  /** Its texture, and those it shows in turn. */
  texture: WebGLTexture;
  pages: Map<LayerTexture, WebGLTexture> | null;
  orm: WebGLTexture | null;
  normalMap: WebGLTexture | null;
  emissive: WebGLTexture | null;
};

/** A geoset of a batch on the card: its vertices with the batch's copies, and its layers. */
type Drawn = {
  geoset: MapGeoset;
  vao: WebGLVertexArrayObject;
  triangles: WebGLBuffer;
  layers: DrawnLayer[];
  /** Its layer that says where it is, for picking: one that covers or mixes with what is behind it, if it has any. */
  body: DrawnLayer | undefined;
  /** What cliffNormals.ts reads of it. */
  positions: Float32Array;
  normals: Float32Array;
  /** A cliff's normals, every copy's; null until every cliff's model has loaded. */
  joined: WebGLTexture | null;
};

/**
 * A batch on the card: its geosets, those that blend by what goes over what, its model, how far that reaches from its
 * origin, and how many of its copies its instance buffer holds now (only those the last pass could see; all of them when
 * `whole`).
 */
type Loaded = {
  batch: Batch;
  stored: StoredModel;
  geosets: Drawn[];
  reach: number;
  whole: boolean;
};

/**
 * What to draw of the models: what is solid, all of its layers; only its first layers, for its depth and shape; what blends,
 * which goes over the rest and writes no depth; or all of them in the colours of their things' numbers, for picking.
 */
export type Part = "solid" | "shape" | "blended" | "numbers";

export class ModelLayer {
  private readonly program: WebGLProgram;
  private readonly store: ModelStore;
  /** The ground's heights without cliff levels, which cliffs stand on, and the greatest of them either way. */
  private readonly relief: { texture: WebGLTexture; reach: number };
  /** What a layer shows whose texture is missing: white in Classic, black in the others (seen in 3.0.1). */
  private readonly missing: WebGLTexture;
  private readonly uniforms: Record<string, WebGLUniformLocation | null>;
  /** Each batch's copies on the card, and those whose models have been asked for. */
  private readonly instances = new Map<Batch, WebGLBuffer>();
  private readonly asked = new Set<Batch>();
  private readonly loaded: Loaded[] = [];
  /** The edges of each geoset's triangles, by its triangles' buffer, made when wireframe is first drawn. */
  private readonly wires = new Map<WebGLBuffer, { buffer: WebGLBuffer; count: number }>();
  /** Where the copies a pass can see are packed before they go to the card. */
  private scratch = new Float32Array(0);
  /** The clock the animations play by, in seconds; the renderer sets it before each frame. */
  time = 0;
  /** The camera's axes, toward the eye, right and up, by which what faces it turns; set as the clock is. */
  camera = mat3.create();
  private stopped = false;

  constructor(
    private readonly gl: WebGL2RenderingContext,
    private readonly terrain: Terrain,
    url: (path: string) => string,
    private readonly changed: () => void,
    private readonly failed: (batch: Batch) => void,
    /** Whether it lights as HD and Definitive Edition do, in linear colour. */
    private readonly pbr: boolean,
  ) {
    this.program = program(gl, modelVertex, modelFragment);
    this.store = new ModelStore(gl, url);
    this.uniforms = Object.fromEntries(
      modelUniforms.map((name) => [name, gl.getUniformLocation(this.program, name)]),
    );
    this.relief = {
      texture: floatTexture(gl, terrain.columns, terrain.rows, terrain.relief),
      reach: reliefReach(terrain.relief),
    };
    this.missing = plainTexture(gl, pbr ? [0, 0, 0, 255] : [255, 255, 255, 255]);
  }

  // Lights the loaded cliffs without seams.
  private join(): void {
    const { gl } = this;
    const cliffs = this.loaded.filter(({ batch }) => batch.cliff);
    if (cliffs.length === 0) return;
    const joined = cliffNormals(
      cliffs.map(({ batch, geosets }) => ({
        ...batch,
        hard: this.pbr && hardEdged(batch.model),
        geosets,
      })),
      this.terrain,
    );
    cliffs.forEach(({ geosets }, index) => {
      geosets.forEach((geoset, k) => {
        const normals = joined[index]?.[k] ?? new Float32Array();
        const down = Math.max(Math.ceil(normals.length / 3 / normalsAcross), 1);
        const texels = new Float32Array(normalsAcross * down * 3);
        texels.set(normals);
        if (geoset.joined) gl.deleteTexture(geoset.joined);
        geoset.joined = floatTexture(gl, normalsAcross, down, texels, 3);
      });
    });
  }

  private clearLoaded(): void {
    const { gl } = this;
    for (const { geosets } of this.loaded) {
      for (const { vao, joined } of geosets) {
        gl.deleteVertexArray(vao);
        if (joined) gl.deleteTexture(joined);
      }
    }
    this.loaded.length = 0;
  }

  /** Draws `batches` in place of those it drew, once `load` has run. The models and textures it has loaded stay. */
  replace(batches: readonly Batch[]): void {
    const { gl } = this;
    this.clearLoaded();
    for (const buffer of this.instances.values()) gl.deleteBuffer(buffer);
    this.instances.clear();
    this.asked.clear();
    for (const batch of batches) this.give(batch);
  }

  /** Whether any loaded model plays an animation, so the view must be drawn again each frame. */
  get moving(): boolean {
    return this.loaded.some(({ stored }) => stored.model.animation.frames > 1);
  }

  /** Loads the models of the batches not loaded yet, those nearest `near` first, a few at a time. */
  async load(near: [number, number]): Promise<void> {
    const distance = (batch: Batch) =>
      Math.hypot((batch.instances[12] ?? 0) - near[0], (batch.instances[13] ?? 0) - near[1]);
    const queue = [...this.instances.keys()]
      .filter((batch) => !this.asked.has(batch))
      .sort((a, b) => distance(a) - distance(b));
    for (const batch of queue) this.asked.add(batch);
    const worker = async () => {
      for (let batch = queue.shift(); batch; batch = queue.shift()) {
        if (this.stopped) return;
        await this.loadBatch(batch);
      }
    };
    await Promise.all(Array.from({ length: 6 }, worker));
    if (this.stopped) return;
    // What blends goes over one another in the same order whichever came first.
    const place = new Map([...this.instances.keys()].map((batch, index) => [batch, index]));
    this.loaded.sort((a, b) => (place.get(a.batch) ?? 0) - (place.get(b.batch) ?? 0));
    this.join();
  }

  /** Draws the copies of the batches `shown`: the parts asked for, one after the other. */
  draw(
    viewProjection: mat4,
    light: Lighting,
    parts: readonly Part[],
    shown: (batch: Batch) => boolean = () => true,
  ): void {
    const { gl, terrain, uniforms } = this;
    gl.useProgram(this.program);
    gl.uniformMatrix4fv(uniforms.viewProjection ?? null, false, viewProjection);
    gl.uniformMatrix3fv(uniforms.camera ?? null, false, this.camera);
    gl.uniform2i(uniforms.size ?? null, terrain.columns, terrain.rows);
    gl.uniform2f(uniforms.origin ?? null, terrain.left, terrain.bottom);
    gl.uniform1f(uniforms.time ?? null, this.time);
    setLighting(gl, uniforms, light);
    for (const [name, unit] of Object.entries(modelUnits)) {
      gl.uniform1i(uniforms[name] ?? null, unit);
    }
    this.bind(modelUnits.relief, this.relief.texture);
    const counts = this.cull(viewProjection, shown);
    for (const part of parts) {
      gl.uniform1i(uniforms.picking ?? null, part === "numbers" ? 1 : 0);
      gl.depthMask(part !== "blended");
      for (const loaded of this.loaded) {
        const count = counts.get(loaded) ?? 0;
        const geosets = loaded.geosets.filter(({ geoset }) =>
          part === "numbers" ? true : geoset.solid !== (part === "blended"),
        );
        if (count === 0 || geosets.length === 0) continue;
        this.useModel(loaded);
        for (const drawn of geosets) this.drawGeoset(drawn, loaded, part, count, light.wireframe);
      }
    }
    gl.depthMask(true);
    gl.disable(gl.BLEND);
    gl.disable(gl.CULL_FACE);
    gl.bindVertexArray(null);
  }

  private bind(unit: number, texture: WebGLTexture | null): void {
    if (!texture) return;
    this.gl.activeTexture(this.gl.TEXTURE0 + unit);
    this.gl.bindTexture(this.gl.TEXTURE_2D, texture);
  }

  // A batch's model for the draws after: where it plays its animation from, and whether its copies are cliffs.
  private useModel({ batch, stored }: Loaded): void {
    const { gl, uniforms } = this;
    const { animation } = stored.model;
    gl.uniform1i(uniforms.cliff ?? null, batch.cliff ? 1 : 0);
    gl.uniform1i(uniforms.boneTexels ?? null, stored.poses ? animation.boneTexels : 0);
    gl.uniform1i(uniforms.frames ?? null, animation.frames);
    gl.uniform1f(uniforms.rate ?? null, animation.rate);
    gl.uniform1i(uniforms.sparse ?? null, isSparse(animation) ? 1 : 0);
    this.bind(modelUnits.looks, stored.looks);
    this.bind(modelUnits.poses, stored.poses);
  }

  private drawGeoset(
    drawn: Drawn,
    { batch, stored }: Loaded,
    part: Part,
    count: number,
    wireframe: boolean,
  ): void {
    const { gl, uniforms } = this;
    const { geoset, joined } = drawn;
    gl.bindVertexArray(drawn.vao);
    gl.uniform1i(uniforms.geosetLook ?? null, geoset.look);
    gl.uniform1i(uniforms.fades ?? null, geoset.solid ? 0 : 1);
    gl.uniform1i(uniforms.nearer ?? null, geoset.solid ? 0 : 1);
    gl.uniform1i(uniforms.joined ?? null, joined ? 1 : 0);
    if (joined) {
      this.bind(modelUnits.normals, joined);
      gl.uniform1i(uniforms.vertices ?? null, geoset.positions.length / 3);
    }
    const layers =
      part === "numbers"
        ? [drawn.body]
        : part === "shape"
          ? drawn.layers.slice(0, 1)
          : drawn.layers;
    layers.forEach((each, index) => {
      if (!each) return;
      const { layer } = each;
      const page = each.pages?.get(pageAt(layer, stored.model.loop, this.time * 1000));
      this.bind(modelUnits.diffuse, page ?? each.texture);
      this.useLayer(each);
      // One seen from both sides is drawn whole; cliffs are, whatever their files say.
      if (layer.twoSided || batch.cliff) gl.disable(gl.CULL_FACE);
      else gl.enable(gl.CULL_FACE);
      const covers = part === "numbers" || (geoset.solid && index === 0);
      this.blendAs(covers ? blends.none : layer.blend);
      if (layer.overAll) gl.depthFunc(gl.ALWAYS);
      if (layer.noDepth) gl.depthMask(false);
      if (wireframe) this.drawWire(drawn, count);
      else {
        const { length } = geoset.indices;
        gl.drawElementsInstanced(gl.TRIANGLES, length, gl.UNSIGNED_SHORT, 0, count);
      }
      if (layer.overAll) gl.depthFunc(gl.LEQUAL);
      if (layer.noDepth) gl.depthMask(part !== "blended");
    });
  }

  private useLayer({ layer, orm, normalMap, emissive }: DrawnLayer): void {
    const { gl, uniforms } = this;
    const { texture, hd } = layer;
    const paint =
      texture.name === teamColorId
        ? paints.team
        : texture.name === teamGlowId
          ? paints.glow
          : paints.texture;
    gl.uniform1i(uniforms.paint ?? null, paint);
    gl.uniform1i(uniforms.blend ?? null, layer.blend);
    gl.uniform1i(uniforms.layerLook ?? null, layer.look);
    gl.uniform1i(uniforms.second ?? null, layer.coordinates);
    gl.uniform1i(uniforms.unshaded ?? null, layer.unshaded ? 1 : 0);
    gl.uniform1i(uniforms.unfogged ?? null, layer.unfogged ? 1 : 0);
    gl.uniform1i(uniforms.hd ?? null, hd ? 1 : 0);
    gl.uniform1i(uniforms.mapped ?? null, normalMap ? 1 : 0);
    if (!hd) return;
    gl.uniform1i(uniforms.glossy ?? null, orm ? 1 : 0);
    gl.uniform1i(uniforms.glowing ?? null, emissive ? 1 : 0);
    gl.uniform3fv(uniforms.rim ?? null, hd.rim?.color ?? [0, 0, 0]);
    gl.uniform1f(uniforms.rimTeam ?? null, hd.rim?.team ?? 0);
    this.bind(modelUnits.orm, orm);
    this.bind(modelUnits.normalMap, normalMap);
    this.bind(modelUnits.emissive, emissive);
  }

  // How what is drawn next goes over what is there.
  private blendAs(blend: number): void {
    const { gl } = this;
    if (blend === blends.none) {
      gl.disable(gl.BLEND);
      return;
    }
    gl.enable(gl.BLEND);
    if (blend === blends.add || blend === blends.addAlpha) gl.blendFunc(gl.SRC_ALPHA, gl.ONE);
    else if (blend === blends.modulate) gl.blendFunc(gl.ZERO, gl.SRC_COLOR);
    else if (blend === blends.modulate2x) gl.blendFunc(gl.DST_COLOR, gl.SRC_COLOR);
    else gl.blendFunc(gl.SRC_ALPHA, gl.ONE_MINUS_SRC_ALPHA);
  }

  // A geoset's triangles as lines; its vertex array, which is bound, gets its triangles back.
  private drawWire({ triangles, geoset }: Drawn, count: number): void {
    const { gl } = this;
    let wire = this.wires.get(triangles);
    if (!wire) {
      const lines = lineIndices(geoset.indices);
      wire = { buffer: gl.createBuffer(), count: lines.length };
      gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, wire.buffer);
      gl.bufferData(gl.ELEMENT_ARRAY_BUFFER, lines, gl.STATIC_DRAW);
      this.wires.set(triangles, wire);
    }
    gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, wire.buffer);
    gl.drawElementsInstanced(gl.LINES, wire.count, gl.UNSIGNED_SHORT, 0, count);
    gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, triangles);
  }

  // How many copies of each shown batch this view can see, those copies put in its instance buffer, in order.
  private cull(viewProjection: mat4, shown: (batch: Batch) => boolean): Map<Loaded, number> {
    const { gl } = this;
    const counts = new Map<Loaded, number>();
    for (const loaded of this.loaded) {
      const { batch } = loaded;
      if (!shown(batch)) continue;
      if (this.scratch.length < batch.count * instanceFloats) {
        this.scratch = new Float32Array(batch.count * instanceFloats);
      }
      const kept = seen(batch.instances, batch.count, viewProjection, loaded.reach, this.scratch);
      counts.set(loaded, kept.count);
      const whole = kept.count === batch.count;
      if (kept.count === 0 || (whole && loaded.whole)) continue;
      gl.bindBuffer(gl.ARRAY_BUFFER, this.instances.get(batch) ?? null);
      gl.bufferSubData(gl.ARRAY_BUFFER, 0, kept.instances.subarray(0, kept.count * instanceFloats));
      loaded.whole = whole;
    }
    return counts;
  }

  dispose(): void {
    const { gl } = this;
    this.stopped = true;
    this.clearLoaded();
    this.store.dispose();
    for (const buffer of this.instances.values()) gl.deleteBuffer(buffer);
    for (const wire of this.wires.values()) gl.deleteBuffer(wire.buffer);
    gl.deleteTexture(this.relief.texture);
    gl.deleteTexture(this.missing);
    gl.deleteProgram(this.program);
  }

  // Puts a batch on the card, with the models its own brings along; one that shows nothing at all is told to `failed`.
  private async loadBatch(batch: Batch): Promise<void> {
    const own = await this.put(batch);
    const brought = await Promise.all(
      own.links.map((link) => {
        const linked = linkedBatch(batch, link);
        this.give(linked);
        this.asked.add(linked);
        return this.put(linked);
      }),
    );
    const shows = [own, ...brought].some((each) => each.shows);
    if (!shows && !this.stopped && this.instances.has(batch)) this.failed(batch);
  }

  // Makes room on the card for a batch's copies.
  private give(batch: Batch): void {
    const { gl } = this;
    const buffer = gl.createBuffer();
    gl.bindBuffer(gl.ARRAY_BUFFER, buffer);
    gl.bufferData(gl.ARRAY_BUFFER, batch.instances, gl.DYNAMIC_DRAW);
    this.instances.set(batch, buffer);
  }

  // Loads a batch's model and what it draws of it. A batch replaced while it loaded has lost its buffer, and is dropped.
  private async put(batch: Batch): Promise<{ shows: boolean; links: ModelLink[] }> {
    const stored = await this.store.model(batch.model, batch.pose);
    if (!stored || this.stopped || !this.instances.has(batch)) return { shows: false, links: [] };
    const { links } = stored.model;
    // A model of several shapes draws the batch's variation's geosets, and those of every variation.
    const own = ownGeosets(stored.model, batch.variation);
    if (own.length === 0) return { shows: false, links };
    const layers = await Promise.all(
      own.map(({ layers, tangents }) =>
        Promise.all(layers.map((layer) => this.loadLayer(layer, batch, tangents !== null))),
      ),
    );
    const copies = this.instances.get(batch);
    if (this.stopped || !copies) return { shows: false, links: [] };
    const geosets = own.flatMap((geoset, index): Drawn[] => {
      const buffers = stored.buffers[stored.model.geosets.indexOf(geoset)];
      const drawn = layers[index] ?? [];
      if (!buffers) return [];
      return [
        {
          geoset,
          vao: vertexArray(this.gl, buffers, copies, instanceFloats),
          triangles: buffers.indices,
          layers: drawn,
          body: drawn.find(({ layer }) => layer.blend <= blends.blend) ?? drawn[0],
          positions: geoset.positions,
          normals: geoset.normals,
          joined: null,
        },
      ];
    });
    const positions = own.map((geoset) => geoset.positions);
    this.loaded.push({
      batch,
      stored,
      geosets: geosets.sort((a, b) => a.geoset.priority - b.geoset.priority),
      // A cliff stands on the ground's relief, which its copy's place leaves out.
      reach: modelReach(positions, stored.model.animation) + (batch.cliff ? this.relief.reach : 0),
      whole: true,
    });
    this.changed();
    return { shows: true, links };
  }

  private async loadLayer(layer: MapLayer, batch: Batch, tangents: boolean): Promise<DrawnLayer> {
    const { hd } = layer;
    const image = async (texture: LayerTexture) => {
      if (texture.name === teamColorId) return this.missing;
      const glow = texture.name === teamGlowId;
      const paths = glow ? [glowPath] : texturePaths(texture.name, batch, hd !== null);
      return (await this.store.texture(paths, texture, this.pbr)) ?? this.missing;
    };
    const map = (texture: LayerTexture | null | undefined, paths: string[], srgb = false) =>
      this.store.texture(paths, texture ?? layer.texture, srgb);
    const glowing = typeof hd?.emissive?.name === "string" ? [hd.emissive.name] : [];
    const [texture, orm, normalMap, emissive, ...pages] = await Promise.all([
      image(layer.texture),
      map(hd?.orm, mapPaths(layer, batch, "orm")),
      // The normal map counts only with the tangents to turn it by.
      map(hd?.normal, tangents ? mapPaths(layer, batch, "normal") : []),
      map(hd?.emissive, glowing, this.pbr),
      ...[...(layer.pages?.values() ?? [])].map(
        async (page): Promise<[LayerTexture, WebGLTexture]> => [page, await image(page)],
      ),
    ]);
    const shows = layer.pages ? new Map(pages) : null;
    return { layer, texture, pages: shows, orm, normalMap, emissive };
  }
}
