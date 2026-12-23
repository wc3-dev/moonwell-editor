/**
 * Draws models: each batch's copies in one instanced draw a layer of a geoset. What is solid comes first, a geoset's layers
 * over one another; what blends goes over it after, a model's geosets and particles in the game's order (turns.ts). A cliff's vertices stand on the ground
 * beneath them: each is raised by the height (without cliff levels) blended from the four corners of the tile it falls in,
 * as the ground is, so the model meets the ground beside it without a gap, and lit without a seam to it or to the next cliff
 * (cliffNormals.ts). Models load in the background, nearest the camera first; a model that is missing, cannot be read or
 * draws nothing is told to `failed`, and its things become markers. Each layer of models is lit by the light it is
 * given: the cliffs by the tileset's terrain light, the things by its unit light.
 *
 * Reforged and Definitive Edition have the fires, clouds and glows of many models as effects of another program, and not all
 * of them are known (model/effects.ts). A model that is nothing but such an unknown one there is drawn as Classic has it, whose
 * effects are the game's own particles, but fainter.
 */
import { mat3, type mat4 } from "gl-matrix";
import type { GraphicsMode } from "../../bridge/index.ts";
import { isSparse } from "../model/animation.ts";
import { mapPaths, texturePaths } from "../model/files.ts";
import { blends, type LayerTexture, teamColorId, teamGlowId } from "../model/layers.ts";
import { type MapGeoset, type MapLayer, type ModelLink, pageAt } from "../model/model.ts";
import type { Terrain } from "../terrain.ts";
import { type Batch, instanceFloats, linkedBatch } from "./batches.ts";
import { blendAs, covers } from "./blending.ts";
import { cliffNormals, hardEdged } from "./cliffNormals.ts";
import { modelReach, reliefReach, seen } from "./culling.ts";
import { type Lighting, setLighting } from "./lighting.ts";
import {
  modelFragment,
  modelUniforms,
  modelUnits,
  modelVertex,
  nearerBy,
  normalsAcross,
  paints,
} from "./modelShader.ts";
import { ModelStore, particleArray, type StoredModel, vertexArray } from "./modelStore.ts";
import { type DrawnEmitter, ParticlePass } from "./particles.ts";
import { floatTexture, plainTexture, program } from "./program.ts";
import { inTurn, nearest, type Turn } from "./turns.ts";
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

/** A geoset or an emitter that blends, by what says when its turn comes. */
type Blending = Turn & { drawn: Drawn | DrawnEmitter };

/**
 * A batch on the card: its geosets and emitters, those geosets that are solid, and what blends of both; its model, how far
 * that reaches from its origin, and whether its instance buffer holds all of its copies now, or only those the last pass
 * could see.
 */
type Loaded = {
  batch: Batch;
  stored: StoredModel;
  geosets: Drawn[];
  emitters: DrawnEmitter[];
  solid: Drawn[];
  blending: Blending[];
  reach: number;
  whole: boolean;
};

/** What a pass sees of a batch: how many of its copies, and what blends of them in the order it is drawn. */
type Seen = { count: number; blending: readonly Blending[] };

/**
 * What to draw of the models: what is solid, all of its layers; only its first layers, for its depth and shape; what blends,
 * with the particles, which goes over the rest; or all of them in the colours of their things' numbers, for picking, particles
 * only of what is nothing else.
 */
export type Part = "solid" | "shape" | "blended" | "numbers";

/** How strong what is drawn as Classic has it is in the other modes: at this, those of the game come closest to it. */
const borrowed = 0.12;

// How strong a batch is drawn; at full strength to be picked, so that what is faint can be.
const strengthOf = ({ batch }: Loaded, picking: boolean): number =>
  batch.classic && !picking ? borrowed : 1;

const turnOf = ({ priority, middle }: Turn, last = false): Turn => ({ priority, middle, last });

// What a pass draws of a batch for a part, what blends in its order.
function partsOf(
  { geosets, emitters, solid }: Loaded,
  blending: readonly Blending[],
  part: Part,
): readonly (Drawn | DrawnEmitter)[] {
  if (part === "blended") return blending.map(({ drawn }) => drawn);
  if (part === "numbers") return geosets.length > 0 ? geosets : emitters;
  return solid;
}

/** What became of a batch put on the card: whether it shows anything, and what its model has besides. */
type Put = { shows: boolean; links: ModelLink[]; effects: boolean };
const nothing: Put = { shows: false, links: [], effects: false };

export class ModelLayer {
  /** Whether it lights as HD and Definitive Edition do, in linear colour. */
  private readonly pbr: boolean;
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
  /** What draws the particles, made when the first model that gives off any has loaded. */
  private particles: ParticlePass | null = null;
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
    url: (path: string, classic?: boolean) => string,
    private readonly changed: () => void,
    private readonly failed: (batch: Batch) => void,
    mode: GraphicsMode,
  ) {
    this.pbr = mode !== "sd";
    this.program = program(gl, modelVertex, modelFragment);
    this.store = new ModelStore(gl, url, mode);
    this.uniforms = Object.fromEntries(
      modelUniforms.map((name) => [name, gl.getUniformLocation(this.program, name)]),
    );
    this.relief = {
      texture: floatTexture(gl, terrain.columns, terrain.rows, terrain.relief),
      reach: reliefReach(terrain.relief),
    };
    this.missing = plainTexture(gl, this.pbr ? [0, 0, 0, 255] : [255, 255, 255, 255]);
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
    for (const { geosets, emitters } of this.loaded) {
      for (const { vao, joined } of geosets) {
        gl.deleteVertexArray(vao);
        if (joined) gl.deleteTexture(joined);
      }
      for (const { vao } of emitters) gl.deleteVertexArray(vao);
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

  /** Whether any loaded model of the batches `shown` plays an animation or gives off particles, so the view must be drawn again each frame. */
  moves(shown: (batch: Batch) => boolean): boolean {
    return this.loaded.some(
      ({ batch, stored, emitters }) =>
        shown(batch) && (stored.model.animation.frames > 1 || emitters.length > 0),
    );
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
    const { gl, uniforms } = this;
    const picking = parts.includes("numbers");
    const seen = this.cull(
      viewProjection,
      light.eye,
      (loaded) =>
        shown(loaded.batch) &&
        parts.some((part) => partsOf(loaded, loaded.blending, part).length > 0),
    );
    this.begin(viewProjection, light);
    gl.uniform1i(uniforms.picking ?? null, picking ? 1 : 0);
    const { particles, camera, time } = this;
    particles?.begin({ viewProjection, camera, time, light, picking });
    // What the program in hand goes by: a batch for its geosets, its model for its particles.
    let used: Loaded | StoredModel | null = null;
    for (const part of parts) {
      for (const [loaded, { count, blending }] of seen) {
        const { stored } = loaded;
        for (const drawn of partsOf(loaded, blending, part)) {
          if ("emitter" in drawn) {
            if (used !== stored)
              particles?.use(stored.model.animation, stored.looks, strengthOf(loaded, picking));
            used = stored;
            particles?.draw(drawn, count);
          } else {
            if (used !== loaded) this.useModel(loaded, picking);
            used = loaded;
            this.drawGeoset(drawn, loaded, part, count, light.wireframe);
          }
        }
      }
    }
    gl.depthMask(true);
    gl.disable(gl.BLEND);
    gl.disable(gl.CULL_FACE);
    gl.bindVertexArray(null);
  }

  private begin(viewProjection: mat4, light: Lighting): void {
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
  }

  private bind(unit: number, texture: WebGLTexture | null): void {
    if (!texture) return;
    this.gl.activeTexture(this.gl.TEXTURE0 + unit);
    this.gl.bindTexture(this.gl.TEXTURE_2D, texture);
  }

  // Has the geosets after go by a batch's model: where it plays its animation from, and whether its copies are cliffs.
  private useModel(loaded: Loaded, picking: boolean): void {
    const { gl, uniforms } = this;
    const { batch, stored } = loaded;
    const { animation } = stored.model;
    gl.useProgram(this.program);
    gl.uniform1i(uniforms.cliff ?? null, batch.cliff ? 1 : 0);
    gl.uniform1i(uniforms.boneTexels ?? null, stored.poses ? animation.boneTexels : 0);
    gl.uniform1i(uniforms.frames ?? null, animation.frames);
    gl.uniform1f(uniforms.rate ?? null, animation.rate);
    gl.uniform1i(uniforms.sparse ?? null, isSparse(animation) ? 1 : 0);
    gl.uniform1f(uniforms.strength ?? null, strengthOf(loaded, picking));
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
    const solid = batch.cliff ? 0 : nearerBy.solid;
    gl.uniform1f(uniforms.nearer ?? null, geoset.solid ? solid : nearerBy.blended);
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
      const whole = part === "numbers" || (geoset.solid && index === 0);
      if (whole) blendAs(gl, blends.none);
      else blendAs(gl, covers(layer.blend) ? blends.blend : layer.blend);
      if (layer.overAll) gl.depthFunc(gl.ALWAYS);
      // Of what blends only a solid material that is see-through hides what comes after it (seen in 3.0.1 on wings and ghosts).
      gl.depthMask((part !== "blended" || covers(layer.blend)) && !layer.noDepth);
      if (wireframe) this.drawWire(drawn, count);
      else {
        const { length } = geoset.indices;
        gl.drawElementsInstanced(gl.TRIANGLES, length, gl.UNSIGNED_SHORT, 0, count);
      }
      if (layer.overAll) gl.depthFunc(gl.LEQUAL);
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
    // Classic draws every layer by the first coordinates, whatever its file says (seen in 3.0.1, on the caves' walls and floors).
    gl.uniform1i(uniforms.second ?? null, this.pbr ? layer.coordinates : 0);
    gl.uniform1i(uniforms.unshaded ?? null, layer.unshaded ? 1 : 0);
    gl.uniform1i(uniforms.unfogged ?? null, layer.unfogged ? 1 : 0);
    gl.uniform1i(uniforms.hd ?? null, hd ? 1 : 0);
    gl.uniform1i(uniforms.mapped ?? null, normalMap ? 1 : 0);
    if (!hd) return;
    gl.uniform1i(uniforms.glossy ?? null, orm ? 1 : 0);
    gl.uniform1i(uniforms.glowing ?? null, emissive ? 1 : 0);
    gl.uniform1i(uniforms.baked ?? null, hd.baked && orm ? 1 : 0);
    gl.uniform3fv(uniforms.rim ?? null, hd.rim?.color ?? [0, 0, 0]);
    gl.uniform1f(uniforms.rimTeam ?? null, hd.rim?.team ?? 0);
    this.bind(modelUnits.orm, orm);
    this.bind(modelUnits.normalMap, normalMap);
    this.bind(modelUnits.emissive, emissive);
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

  // What a view from `eye` sees of each batch asked for, its copies put in its instance buffer, in order.
  private cull(
    viewProjection: mat4,
    eye: ArrayLike<number>,
    asked: (loaded: Loaded) => boolean,
  ): Map<Loaded, Seen> {
    const { gl } = this;
    const found = new Map<Loaded, Seen>();
    for (const loaded of this.loaded) {
      const { batch } = loaded;
      if (!asked(loaded)) continue;
      if (this.scratch.length < batch.count * instanceFloats) {
        this.scratch = new Float32Array(batch.count * instanceFloats);
      }
      const kept = seen(batch.instances, batch.count, viewProjection, loaded.reach, this.scratch);
      if (kept.count === 0) continue;
      const blending = inTurn(loaded.blending, nearest(kept.instances, kept.count, eye), eye);
      found.set(loaded, { count: kept.count, blending });
      const whole = kept.count === batch.count;
      if (whole && loaded.whole) continue;
      gl.bindBuffer(gl.ARRAY_BUFFER, this.instances.get(batch) ?? null);
      gl.bufferSubData(gl.ARRAY_BUFFER, 0, kept.instances.subarray(0, kept.count * instanceFloats));
      loaded.whole = whole;
    }
    return found;
  }

  dispose(): void {
    const { gl } = this;
    this.stopped = true;
    this.clearLoaded();
    this.particles?.dispose();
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
    if ([own, ...brought].some((each) => each.shows)) return;
    if (this.stopped || !this.instances.has(batch)) return;
    if (own.effects && !batch.classic) {
      const classic = { ...batch, key: `${batch.key}|classic`, classic: true };
      this.give(classic);
      this.asked.add(classic);
      await this.loadBatch(classic);
      return;
    }
    this.failed(batch);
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
  private async put(batch: Batch): Promise<Put> {
    const stored = await this.store.model(batch.model, batch.pose, batch.classic);
    if (!stored || this.stopped || !this.instances.has(batch)) return nothing;
    const { geosets: shapes, links, emitters, effects } = stored.model;
    if (shapes.length === 0 && emitters.length === 0) return { shows: false, links, effects };
    const [layers, pictures] = await Promise.all([
      Promise.all(
        shapes.map(({ layers, tangents }) =>
          Promise.all(layers.map((layer) => this.loadLayer(layer, batch, tangents !== null))),
        ),
      ),
      Promise.all(emitters.map(({ texture }) => this.image(texture, batch, false))),
    ]);
    const copies = this.instances.get(batch);
    if (this.stopped || !copies) return nothing;
    const geosets = shapes.flatMap((geoset, index): Drawn[] => {
      const buffers = stored.buffers[index];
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
    const giving = emitters.flatMap((emitter, index): DrawnEmitter[] => {
      const buffers = stored.emitters[index];
      const picture = pictures[index];
      if (!buffers || !picture) return [];
      const vao = particleArray(this.gl, buffers, copies, instanceFloats);
      const { count, births } = buffers;
      return [{ emitter, index, vao, count, births, picture }];
    });
    if (giving.length > 0) this.particles ??= new ParticlePass(this.gl);
    const positions = shapes.map((geoset) => geoset.positions);
    // A cliff stands on the ground's relief, which its copy's place leaves out.
    const reach =
      modelReach(positions, stored.model.animation) + (batch.cliff ? this.relief.reach : 0);
    const blending = [
      ...geosets
        .filter(({ geoset }) => !geoset.solid)
        .map((drawn) => ({ ...turnOf(drawn.geoset), drawn })),
      // An effect that shines over its thing does so over all of it.
      ...giving.map((drawn) => {
        return { ...turnOf(drawn.emitter, (drawn.emitter.effect?.over ?? 0) > 0), drawn };
      }),
    ];
    this.loaded.push({
      batch,
      stored,
      geosets,
      emitters: giving,
      solid: geosets.filter(({ geoset }) => geoset.solid),
      blending,
      reach: Math.max(reach, ...emitters.map((emitter) => emitter.reach)),
      whole: true,
    });
    this.changed();
    const seen = geosets.some((geoset) =>
      geoset.layers.some(({ layer, texture }) => !layer.blend || !this.store.isClear(texture)),
    );
    return { shows: seen || giving.length > 0, links, effects };
  }

  // The picture a layer or an emitter names, or what stands in for it.
  private async image(texture: LayerTexture, batch: Batch, hd: boolean): Promise<WebGLTexture> {
    if (texture.name === teamColorId) return this.missing;
    const paths = texture.name === teamGlowId ? [glowPath] : texturePaths(texture.name, batch, hd);
    return (await this.store.texture(paths, texture, this.pbr)) ?? this.missing;
  }

  private async loadLayer(layer: MapLayer, batch: Batch, tangents: boolean): Promise<DrawnLayer> {
    const { hd } = layer;
    const image = (texture: LayerTexture) => this.image(texture, batch, hd !== null);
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
