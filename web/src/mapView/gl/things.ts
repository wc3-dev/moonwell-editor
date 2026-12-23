/**
 * Draws models: each batch's copies in one instanced draw a geoset, the solid and alpha-tested geosets first, the
 * blended ones after with the depth left alone. A cliff's vertices stand on the ground beneath them: each is raised by
 * the height (without cliff levels) blended from the four corners of the tile it falls in, as the ground is, so the
 * model meets the ground beside it without a gap, and lit without a seam to it or to the next cliff (cliffNormals.ts).
 * Models load in the background, nearest the camera first; a model that is missing, cannot be read or draws nothing is told
 * to `failed`, and its things become markers. A Classic geoset's team colour is under its texture; an HD geoset's is
 * its texture drawn toward the colour, in hue more than in brightness, where its ORM texture's alpha says (read in the
 * game's shader, 3.0.1). Each layer is lit by
 * the light it is given: the cliffs by the tileset's terrain light, the things by its unit light. A face seen from
 * behind is lit as its back. An HD geoset is lit through its normal map, along its tangents (as HiveWE has it: the
 * map's two channels the tangent and bitangent parts, the bitangent the normal across the tangent on the tangent's fourth
 * number's side), and gives off the light of its emissive map. A model with a Stand animation plays it: its vertices
 * moved by their bones' matrices and its geosets shown by their alphas, both read from textures of the sampled frames
 * (animation.ts), each copy at its own point of the loop, by its number.
 */
import type { mat4 } from "gl-matrix";
import { groundRules } from "../../bridge/index.ts";
import type { Animation } from "../animation.ts";
import { loadModel, type MapModel, mapPaths, ownGeosets, texturePaths } from "../models.ts";
import type { Terrain } from "../terrain.ts";
import { type Batch, instanceFloats } from "./batches.ts";
import { cliffNormals, hardEdged } from "./cliffNormals.ts";
import { modelReach, reliefReach, seen } from "./culling.ts";
import { blockTiles } from "./dark.ts";
import {
  type Lighting,
  lightingUniforms,
  litGlsl,
  setLighting,
  steepenedGlsl,
  vertexLightGlsl,
} from "./lighting.ts";
import { floatTexture, plainTexture, program } from "./program.ts";
import { makeTexture } from "./textures.ts";
import { lineIndices } from "./wire.ts";

const { tileSize } = groundRules;

/** How many normals a row of a cliff's joined normals holds. */
const normalsAcross = 2048;

const vertex = `#version 300 es
precision highp float;
precision highp int;
precision highp sampler2D;
layout(location = 0) in vec3 position;
layout(location = 1) in vec3 normal;
layout(location = 2) in vec2 uv;
layout(location = 3) in vec4 m0;
layout(location = 4) in vec4 m1;
layout(location = 5) in vec4 m2;
layout(location = 6) in vec4 m3;
layout(location = 7) in vec3 tint;
layout(location = 8) in vec3 team;
layout(location = 9) in float number;
layout(location = 10) in vec4 tangent;
layout(location = 11) in uvec4 bones;
layout(location = 12) in vec4 weights;
uniform mat4 viewProjection;
uniform bool animated;
uniform sampler2D poses;
uniform sampler2D alphas;
uniform int frames;
uniform float rate;
uniform float time;
uniform int geosetIndex;
uniform bool cliff;
uniform sampler2D relief;
uniform bool joined;
uniform sampler2D normals;
uniform int vertices;
uniform ivec2 size;
uniform vec2 origin;
out vec2 vUv;
out vec3 vNormal;
out vec3 vLight;
out vec3 vTint;
out vec3 vTeam;
out vec4 vTangent;
out vec3 vWorld;
out vec3 vShade;
out float vAlpha;
flat out float vNumber;
uniform bool pbr;
${vertexLightGlsl}
${steepenedGlsl}
// A bone's matrix in a frame: three rows of four in the poses texture.
mat4 bone(uint b, int f) {
  int x = int(b) * 3;
  return transpose(mat4(texelFetch(poses, ivec2(x, f), 0), texelFetch(poses, ivec2(x + 1, f), 0),
    texelFetch(poses, ivec2(x + 2, f), 0), vec4(0.0, 0.0, 0.0, 1.0)));
}
void main() {
  vec3 p = position;
  vec3 n = normal;
  vec3 t = tangent.xyz;
  vAlpha = 1.0;
  if (animated) {
    // Each copy starts at its own point of the loop, by its number (a cliff's is only its copy's).
    float at = floor(time * rate + (cliff ? 0.0 : fract(number * 0.618034)) * float(frames));
    // A whole-number remainder: a float mod can round up to frames itself and read past the last row.
    int f = clamp(int(at) % frames, 0, frames - 1);
    mat4 s = mat4(0.0);
    float total = 0.0;
    for (int i = 0; i < 4; i++) {
      if (weights[i] > 0.0) {
        s += bone(bones[i], f) * weights[i];
        total += weights[i];
      }
    }
    if (total > 0.0) {
      s /= total;
      p = (s * vec4(p, 1.0)).xyz;
      n = mat3(s) * n;
      t = mat3(s) * t;
    }
    vAlpha = texelFetch(alphas, ivec2(geosetIndex, f), 0).r;
  }
  mat4 m = mat4(m0, m1, m2, m3);
  vec4 world = m * vec4(p, 1.0);
  if (cliff) {
    // Blended from its tile's four corners as the ground is, so the model's edges meet the ground beside it.
    vec2 u = clamp((world.xy - origin) / ${tileSize}.0, vec2(0.0), vec2(size - 1));
    ivec2 c = min(ivec2(floor(u)), max(size - 2, ivec2(0)));
    ivec2 d = min(c + 1, size - 1);
    vec2 f = u - vec2(c);
    float bottom = mix(texelFetch(relief, c, 0).r, texelFetch(relief, ivec2(d.x, c.y), 0).r, f.x);
    float top = mix(texelFetch(relief, ivec2(c.x, d.y), 0).r, texelFetch(relief, d, 0).r, f.x);
    world.z += mix(bottom, top, f.y);
  }
  vUv = uv;
  vWorld = world.xyz;
  // A cliff's team is the corner of the block it takes its shade from (see cliffBatches); its cells start a bit before it.
  vShade = cliff ? vec3(clamp(world.xy, team.xy - 4.0, team.xy + ${blockTiles * tileSize - 4}.0), world.z) : vWorld;
  vNormal = mat3(m) * n;
  if (joined) {
    int texel = int(number) * vertices + gl_VertexID;
    vNormal = normalize(texelFetch(normals, ivec2(texel % ${normalsAcross}, texel / ${normalsAcross}), 0).xyz);
  }
  vLight = vertexLight(vNormal);
  if (pbr && cliff) vNormal = steepened(vNormal);
  vTangent = vec4(mat3(m) * t, tangent.w);
  vTint = tint;
  vTeam = team;
  vNumber = number;
  gl_Position = viewProjection * world;
}`;

const fragment = `#version 300 es
precision highp float;
in vec2 vUv;
in vec3 vNormal;
in vec3 vLight;
in vec3 vTint;
in vec3 vTeam;
in vec4 vTangent;
in vec3 vWorld;
in vec3 vShade;
in float vAlpha;
flat in float vNumber;
uniform sampler2D diffuse;
uniform sampler2D orm;
uniform sampler2D normalMap;
uniform sampler2D emissive;
uniform bool mapped;
uniform bool glowing;
uniform float glow;
uniform int filterMode;
uniform bool teamUnder;
uniform bool glossy;
uniform bool picking;
uniform bool cliff;
out vec4 color;
${litGlsl}
// An HD texture's linear colour drawn toward the team's, as far as \`much\` says.
vec3 inTeam(vec3 rgb, vec3 team, float much) {
  float bright = most(rgb);
  float glare = most(team);
  vec3 hue = mix(rgb / (bright + 0.001), team / (glare + 0.001), sqrt(much));
  return hue * (bright + 0.95 * much * much * (min(bright, glare) - bright));
}
void main() {
  if (vAlpha < 0.01) discard;
  vec4 texel = texture(diffuse, vUv, cliff ? terrainBias() : 0.0);
  if (filterMode == 1 && texel.a < 0.75) discard;
  if (picking) {
    if (filterMode == 2 && texel.a < 0.5) discard;
    uint n = cliff ? 0u : uint(vNumber + 0.5); // a cliff cannot be picked
    color = vec4(float(n & 255u), float((n >> 8) & 255u), float((n >> 16) & 255u), 255.0) / 255.0;
    return;
  }
  vec3 rgb = texel.rgb;
  vec3 n = normalize(gl_FrontFacing ? vNormal : -vNormal);
  if (mapped) {
    vec3 t = normalize(vTangent.xyz - dot(vTangent.xyz, n) * n);
    vec3 b = cross(n, t) * vTangent.w;
    vec2 xy = texture(normalMap, vUv).rg * 2.0 - 1.0;
    n = normalize(t * xy.x + b * xy.y + n * sqrt(max(1.0 - dot(xy, xy), 0.0)));
  }
  if (facing) {
    color = vec4(n * 0.5 + 0.5, filterMode == 2 ? texel.a * vAlpha : 1.0);
    return;
  }
  vec3 shaded;
  if (pbr) {
    vec4 finish = glossy ? texture(orm, vUv) : vec4(1.0, 0.9, 0.0, 0.0);
    vec3 team = linearOf(vTeam);
    if (teamUnder) rgb = mix(team, rgb, texel.a);
    else if (!cliff) rgb = inTeam(rgb, team, finish.a);
    shaded = litBySky(rgb, finish.g, finish.b, n, vWorld);
    if (glowing && !unlit) {
      vec3 light = texture(emissive, vUv).rgb;
      shaded += mix(light, light * team, finish.a) * glow;
    }
    shaded = cliff ? outside(shaded, vWorld) : shaded * linearOf(vTint);
  } else {
    if (teamUnder) rgb = mix(vTeam, rgb, texel.a);
    shaded = (cliff ? litTerrain(rgb, vLight, vShade) : lit(rgb, n, vWorld)) * vTint;
  }
  shaded = shown(shaded, vWorld);
  // Only a cliff is part of the surface the grid and pathing lie on.
  if (cliff) shaded = overlaid(shaded, vWorld);
  color = vec4(onCanvas(shaded), filterMode == 2 ? texel.a * vAlpha : 1.0);
}`;

/** A geoset on the card: its vertex array (the model's buffers and the batch's copies), and how it draws. */
type Drawn = {
  vao: WebGLVertexArrayObject;
  count: number;
  /** Its triangles, on the card and here, from which wireframe's lines are made. */
  triangles: WebGLBuffer | null;
  indices: Uint16Array;
  texture: WebGLTexture;
  /** An HD geoset's ORM texture, null for none. */
  orm: WebGLTexture | null;
  /** An HD geoset's normal map and emissive map, null for none. */
  normalMap: WebGLTexture | null;
  emissive: WebGLTexture | null;
  emissiveGain: number;
  filter: number;
  teamUnder: boolean;
  /** Its number among the model's geosets (its column of the animation's alphas). */
  index: number;
  positions: Float32Array;
  normals: Float32Array;
  /** A cliff's normals, every copy's (see cliffNormals); null until every cliff's model has loaded. */
  joined: WebGLTexture | null;
};

/** A model's animation on the card: its frames' bone matrices and geoset alphas. */
type Moving = { poses: WebGLTexture; alphas: WebGLTexture; frames: number; rate: number };

/** A model on the card: its geosets' buffers, in the order `loadBatch` binds them, and its animation. */
type Made = { model: MapModel; buffers: (WebGLBuffer | null)[][]; moving: Moving | null };

/**
 * A batch on the card: its geosets, its animation, how far its model reaches from its origin, and how many of its copies
 * its instance buffer holds now (only those the last pass could see; all of them when `whole`).
 */
type Loaded = {
  batch: Batch;
  geosets: Drawn[];
  moving: Moving | null;
  reach: number;
  whole: boolean;
};

/**
 * What to draw of the models: the solid and alpha-tested geosets; those that blend, which go over them and write no
 * depth; or all of them in the colours of their things' numbers, for picking.
 */
export type Part = "solid" | "blended" | "numbers";

export class ModelLayer {
  private readonly program: WebGLProgram;
  /** The ground's heights without cliff levels, which cliffs stand on, and the greatest of them either way. */
  private readonly relief: { texture: WebGLTexture; reach: number };
  private readonly white: WebGLTexture;
  private readonly uniforms: Record<string, WebGLUniformLocation | null>;
  /** Each batch's copies on the card, and those whose models have been asked for. */
  private readonly instances = new Map<Batch, WebGLBuffer>();
  private readonly asked = new Set<Batch>();
  private readonly loaded: Loaded[] = [];
  private readonly models = new Map<string, Promise<Made | null>>();
  private readonly movingTextures: WebGLTexture[] = [];
  /** The edges of each geoset's triangles, by its triangles' buffer, made when wireframe is first drawn. */
  private readonly wires = new Map<WebGLBuffer, { buffer: WebGLBuffer; count: number }>();
  /** Where the copies a pass can see are packed before they go to the card. */
  private scratch = new Float32Array(0);
  /** The clock the animations play by, in seconds; the renderer sets it before each frame. */
  time = 0;
  private readonly textures = new Map<string, Promise<WebGLTexture | null>>();
  private readonly owned: WebGLBuffer[] = [];
  private stopped = false;

  constructor(
    private readonly gl: WebGL2RenderingContext,
    private readonly terrain: Terrain,
    /** The address of a file of the map or the game, by its path. */
    private readonly url: (path: string) => string,
    private readonly changed: () => void,
    private readonly failed: (batch: Batch) => void,
    /** Whether it lights as HD and Definitive Edition do, in linear colour. */
    private readonly pbr: boolean,
  ) {
    this.program = program(gl, vertex, fragment);
    this.uniforms = Object.fromEntries(
      [
        "viewProjection",
        "cliff",
        "relief",
        "joined",
        "normals",
        "vertices",
        "size",
        "origin",
        "diffuse",
        "orm",
        "normalMap",
        "emissive",
        "mapped",
        "glowing",
        "glow",
        "filterMode",
        "teamUnder",
        "glossy",
        "picking",
        "animated",
        "poses",
        "alphas",
        "frames",
        "rate",
        "time",
        "geosetIndex",
        ...lightingUniforms,
      ].map((name) => [name, gl.getUniformLocation(this.program, name)]),
    );
    this.relief = {
      texture: floatTexture(gl, terrain.columns, terrain.rows, terrain.relief),
      reach: reliefReach(terrain.relief),
    };
    this.white = plainTexture(gl, [255, 255, 255, 255]);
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
    for (const batch of batches) {
      const buffer = gl.createBuffer();
      gl.bindBuffer(gl.ARRAY_BUFFER, buffer);
      gl.bufferData(gl.ARRAY_BUFFER, batch.instances, gl.DYNAMIC_DRAW);
      this.instances.set(batch, buffer);
    }
  }

  /** Whether any loaded model plays an animation, so the view must be drawn again each frame. */
  get moving(): boolean {
    return this.loaded.some((loaded) => loaded.moving);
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
    if (!this.stopped) this.join();
  }

  /** Draws the copies of the batches `shown`: the parts asked for, one after the other. */
  draw(
    viewProjection: mat4,
    light: Lighting,
    parts: readonly Part[],
    shown: (batch: Batch) => boolean = () => true,
  ): void {
    const { gl, terrain } = this;
    gl.useProgram(this.program);
    gl.uniformMatrix4fv(this.uniforms.viewProjection ?? null, false, viewProjection);
    gl.uniform2i(this.uniforms.size ?? null, terrain.columns, terrain.rows);
    gl.uniform2f(this.uniforms.origin ?? null, terrain.left, terrain.bottom);
    setLighting(gl, this.uniforms, light);
    gl.activeTexture(gl.TEXTURE1);
    gl.bindTexture(gl.TEXTURE_2D, this.relief.texture);
    gl.uniform1i(this.uniforms.relief ?? null, 1);
    gl.uniform1i(this.uniforms.diffuse ?? null, 0);
    gl.uniform1i(this.uniforms.orm ?? null, 2);
    gl.uniform1i(this.uniforms.normalMap ?? null, 4);
    gl.uniform1i(this.uniforms.emissive ?? null, 5);
    gl.uniform1i(this.uniforms.poses ?? null, 6);
    gl.uniform1i(this.uniforms.alphas ?? null, 3);
    gl.uniform1i(this.uniforms.normals ?? null, 9);
    gl.uniform1f(this.uniforms.time ?? null, this.time);
    gl.disable(gl.CULL_FACE);
    const counts = this.cull(viewProjection, shown);
    for (const part of parts) {
      const picking = part === "numbers";
      gl.uniform1i(this.uniforms.picking ?? null, picking ? 1 : 0);
      if (part === "blended") {
        gl.enable(gl.BLEND);
        gl.blendFunc(gl.SRC_ALPHA, gl.ONE_MINUS_SRC_ALPHA);
        gl.depthMask(false);
      } else {
        gl.disable(gl.BLEND);
      }
      for (const loaded of this.loaded) {
        const { batch, geosets, moving } = loaded;
        const count = counts.get(loaded) ?? 0;
        if (count === 0) continue;
        gl.uniform1i(this.uniforms.cliff ?? null, batch.cliff ? 1 : 0);
        gl.uniform1i(this.uniforms.animated ?? null, moving ? 1 : 0);
        if (moving) {
          gl.uniform1i(this.uniforms.frames ?? null, moving.frames);
          gl.uniform1f(this.uniforms.rate ?? null, moving.rate);
          gl.activeTexture(gl.TEXTURE6);
          gl.bindTexture(gl.TEXTURE_2D, moving.poses);
          gl.activeTexture(gl.TEXTURE3);
          gl.bindTexture(gl.TEXTURE_2D, moving.alphas);
        }
        for (const geoset of geosets) {
          const blends = geoset.filter === 2;
          if (!picking && blends !== (part === "blended")) continue;
          gl.activeTexture(gl.TEXTURE0);
          gl.bindTexture(gl.TEXTURE_2D, geoset.texture);
          gl.uniform1i(this.uniforms.filterMode ?? null, geoset.filter);
          gl.uniform1i(this.uniforms.geosetIndex ?? null, geoset.index);
          gl.uniform1i(this.uniforms.teamUnder ?? null, geoset.teamUnder ? 1 : 0);
          gl.uniform1i(this.uniforms.glossy ?? null, geoset.orm ? 1 : 0);
          gl.uniform1i(this.uniforms.mapped ?? null, geoset.normalMap ? 1 : 0);
          gl.uniform1i(this.uniforms.glowing ?? null, geoset.emissive ? 1 : 0);
          gl.uniform1f(this.uniforms.glow ?? null, geoset.emissiveGain);
          if (geoset.normalMap) {
            gl.activeTexture(gl.TEXTURE4);
            gl.bindTexture(gl.TEXTURE_2D, geoset.normalMap);
          }
          if (geoset.emissive) {
            gl.activeTexture(gl.TEXTURE5);
            gl.bindTexture(gl.TEXTURE_2D, geoset.emissive);
          }
          if (geoset.orm) {
            gl.activeTexture(gl.TEXTURE2);
            gl.bindTexture(gl.TEXTURE_2D, geoset.orm);
          }
          gl.uniform1i(this.uniforms.joined ?? null, geoset.joined ? 1 : 0);
          if (geoset.joined) {
            gl.activeTexture(gl.TEXTURE9);
            gl.bindTexture(gl.TEXTURE_2D, geoset.joined);
            gl.uniform1i(this.uniforms.vertices ?? null, geoset.positions.length / 3);
          }
          gl.bindVertexArray(geoset.vao);
          if (light.wireframe) this.drawWire(geoset, count);
          else gl.drawElementsInstanced(gl.TRIANGLES, geoset.count, gl.UNSIGNED_SHORT, 0, count);
        }
      }
      gl.depthMask(true);
    }
    gl.bindVertexArray(null);
  }

  // A geoset's triangles as lines; its vertex array, which is bound, gets its triangles back.
  private drawWire(geoset: Drawn, count: number): void {
    const { gl } = this;
    if (!geoset.triangles) return;
    let wire = this.wires.get(geoset.triangles);
    if (!wire) {
      const lines = lineIndices(geoset.indices);
      wire = { buffer: gl.createBuffer(), count: lines.length };
      gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, wire.buffer);
      gl.bufferData(gl.ELEMENT_ARRAY_BUFFER, lines, gl.STATIC_DRAW);
      this.wires.set(geoset.triangles, wire);
    }
    gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, wire.buffer);
    gl.drawElementsInstanced(gl.LINES, wire.count, gl.UNSIGNED_SHORT, 0, count);
    gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, geoset.triangles);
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
    for (const buffer of this.instances.values()) gl.deleteBuffer(buffer);
    for (const wire of this.wires.values()) gl.deleteBuffer(wire.buffer);
    for (const buffer of this.owned) gl.deleteBuffer(buffer);
    for (const texture of this.textures.values())
      void texture.then((made) => made && gl.deleteTexture(made));
    for (const texture of this.movingTextures) gl.deleteTexture(texture);
    gl.deleteTexture(this.relief.texture);
    gl.deleteTexture(this.white);
    gl.deleteProgram(this.program);
  }

  // A batch replaced while it loaded has lost its buffer, and is dropped.
  private async loadBatch(batch: Batch): Promise<void> {
    const model = await this.model(batch.model);
    if (this.stopped || !this.instances.has(batch)) return;
    // A model of several shapes draws the batch's variation's geosets, and those of every variation; a thing whose
    // shape draws nothing is a marker, as one whose model draws nothing.
    const own = model ? ownGeosets(model.model, batch.variation) : [];
    if (!model || own.length === 0) {
      this.failed(batch);
      return;
    }
    const geosets = await Promise.all(
      own.map(async (geoset) => {
        const [texture, orm, normalMap, emissive] = await Promise.all([
          this.file(texturePaths(geoset.texture, batch, geoset.hd), this.pbr),
          this.file(mapPaths(geoset, batch, "orm")),
          // The normal map counts only with the tangents to turn it by.
          this.file(geoset.tangents ? mapPaths(geoset, batch, "normal") : []),
          this.file(geoset.emissive ? [geoset.emissive] : [], this.pbr),
        ]);
        return {
          geoset,
          texture,
          orm,
          normalMap,
          emissive,
          buffers: model.buffers[model.model.geosets.indexOf(geoset)] ?? [],
        };
      }),
    );
    if (this.stopped || !this.instances.has(batch)) return;
    const { gl } = this;
    const instances = this.instances.get(batch) ?? null;
    this.loaded.push({
      batch,
      // A cliff stands on the ground's relief, which its copy's place leaves out.
      reach:
        modelReach(
          own.map((geoset) => geoset.positions),
          model.model.animation,
        ) + (batch.cliff ? this.relief.reach : 0),
      whole: true,
      moving: model.moving,
      geosets: geosets.map(({ geoset, texture, orm, normalMap, emissive, buffers }) => {
        const vao = gl.createVertexArray();
        gl.bindVertexArray(vao);
        const [positions, normals, uvs, indices, tangents, skin] = buffers;
        gl.bindBuffer(gl.ARRAY_BUFFER, skin ?? null);
        gl.enableVertexAttribArray(11);
        gl.vertexAttribIPointer(11, 4, gl.UNSIGNED_BYTE, 8, 0);
        gl.enableVertexAttribArray(12);
        gl.vertexAttribPointer(12, 4, gl.UNSIGNED_BYTE, true, 8, 4);
        if (tangents) {
          gl.bindBuffer(gl.ARRAY_BUFFER, tangents);
          gl.enableVertexAttribArray(10);
          gl.vertexAttribPointer(10, 4, gl.FLOAT, false, 0, 0);
        } else {
          gl.disableVertexAttribArray(10);
        }
        for (const [location, buffer, size] of [
          [0, positions, 3],
          [1, normals, 3],
          [2, uvs, 2],
        ] as const) {
          gl.bindBuffer(gl.ARRAY_BUFFER, buffer ?? null);
          gl.enableVertexAttribArray(location);
          gl.vertexAttribPointer(location, size, gl.FLOAT, false, 0, 0);
        }
        gl.bindBuffer(gl.ARRAY_BUFFER, instances);
        const stride = instanceFloats * 4;
        for (let column = 0; column < 4; column++) {
          gl.enableVertexAttribArray(3 + column);
          gl.vertexAttribPointer(3 + column, 4, gl.FLOAT, false, stride, column * 16);
          gl.vertexAttribDivisor(3 + column, 1);
        }
        for (const [location, size, offset] of [
          [7, 3, 16],
          [8, 3, 19],
          [9, 1, 22],
        ] as const) {
          gl.enableVertexAttribArray(location);
          gl.vertexAttribPointer(location, size, gl.FLOAT, false, stride, offset * 4);
          gl.vertexAttribDivisor(location, 1);
        }
        gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, indices ?? null);
        gl.bindVertexArray(null);
        return {
          vao,
          count: geoset.indices.length,
          triangles: indices ?? null,
          indices: geoset.indices,
          texture: texture ?? this.white,
          orm,
          normalMap: tangents ? normalMap : null,
          emissive,
          emissiveGain: geoset.emissiveGain,
          filter: geoset.filter,
          teamUnder: geoset.teamUnder,
          index: geoset.index,
          positions: geoset.positions,
          normals: geoset.normals,
          joined: null,
        };
      }),
    });
    this.changed();
  }

  // A model's geometry on the card, once a path however many batches draw it.
  private model(path: string) {
    let known = this.models.get(path);
    if (!known) {
      known = loadModel(this.url(path)).then((model) => {
        if (!model || this.stopped) return null;
        const { gl } = this;
        // Each geoset's positions, normals, uvs, indices, for an HD geoset tangents (null without), and skin.
        const buffers = model.geosets.map((geoset) =>
          (
            [
              [gl.ARRAY_BUFFER, geoset.positions],
              [gl.ARRAY_BUFFER, geoset.normals],
              [gl.ARRAY_BUFFER, geoset.uvs],
              [gl.ELEMENT_ARRAY_BUFFER, geoset.indices],
              [gl.ARRAY_BUFFER, geoset.tangents],
              [gl.ARRAY_BUFFER, geoset.skin],
            ] as const
          ).map(([target, data]) => {
            if (!data) return null;
            const buffer = gl.createBuffer();
            gl.bindBuffer(target, buffer);
            gl.bufferData(target, data, gl.STATIC_DRAW);
            this.owned.push(buffer);
            return buffer;
          }),
        );
        const { animation, geosets } = model;
        const moves = animation && geosets.length > 0;
        return { model, buffers, moving: moves ? this.animationTextures(animation) : null };
      });
      this.models.set(path, known);
    }
    return known;
  }

  // An animation's frames as textures: a row a frame, three texels a bone; a texel a geoset.
  private animationTextures(animation: Animation): Moving {
    const { gl } = this;
    // A texture is at least a texel wide: a model may have no bones.
    const texture = (width: number, format: number, type: number, values: Float32Array) => {
      const data = values.length > 0 ? values : null;
      const made = gl.createTexture();
      gl.bindTexture(gl.TEXTURE_2D, made);
      gl.pixelStorei(gl.UNPACK_ALIGNMENT, 1);
      gl.texImage2D(gl.TEXTURE_2D, 0, format, width, animation.frames, 0, type, gl.FLOAT, data);
      gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.NEAREST);
      gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.NEAREST);
      this.movingTextures.push(made);
      return made;
    };
    return {
      poses: texture(Math.max(animation.bones * 3, 1), gl.RGBA32F, gl.RGBA, animation.poses),
      alphas: texture(Math.max(animation.geosets, 1), gl.R32F, gl.RED, animation.alphas),
      frames: animation.frames,
      rate: animation.rate,
    };
  }

  // A texture: the first of its files that loads (a geoset's, see texturePaths), read as linear colour with `srgb`; null
  // for none (a diffuse drawn white).
  private file(paths: string[], srgb = false): Promise<WebGLTexture | null> {
    if (paths.length === 0) return Promise.resolve(null);
    const key = [srgb ? "srgb" : "", ...paths].join("|").toLowerCase();
    let known = this.textures.get(key);
    if (!known) {
      known = (async () => {
        for (const path of paths) {
          try {
            const response = await fetch(this.url(path));
            if (!response.ok) continue;
            const data = await response.arrayBuffer();
            const made = this.stopped ? null : makeTexture(this.gl, data, false, srgb);
            if (made) return made;
          } catch {
            // the next file, if any
          }
        }
        return null;
      })();
      this.textures.set(key, known);
    }
    return known;
  }
}
