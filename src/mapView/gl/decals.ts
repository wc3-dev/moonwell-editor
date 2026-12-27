/**
 * Pictures that lie on the ground as it lies, unturned: the paving around a building, and in Classic the shadows of units
 * and items (black, their alpha the shadow). Each is drawn on the tiles under it, on the very triangles the ground has there,
 * and lit as the ground is; under a cliff's model, where no ground shows, nothing of it is. A unit's shadow lies on the
 * water too, the stronger the more the water hides (seen in 3.0.1). One draw a picture.
 */
import type { mat4 } from "gl-matrix";
import { groundRules, type PlacedThing, type WaterLook } from "../../bridge/index.ts";
import type { Terrain } from "../terrain.ts";
import type { Land } from "./land.ts";
import {
  type Lighting,
  lightingUniforms,
  litGlsl,
  setLighting,
  steepenedGlsl,
  vertexLightGlsl,
} from "./lighting.ts";
import { program, shaders } from "./program.ts";
import { dropTexture } from "./textures.ts";
import { bindTexture, type UniformsIn, uniformsOf } from "./uniforms.ts";
import { setWaterColor, waterColorGlsl, waterColorUniforms } from "./water.ts";

const { tileSize, drawn, wet } = groundRules;

/** How much of the shadow pictures' alpha counts (measured in 3.0.1 on 125 units). */
export const shadowStrength = 2 / 3;

/** A picture and the part of the ground it covers; its top is north. */
export type Decal = {
  picture: string;
  left: number;
  bottom: number;
  width: number;
  height: number;
};

/** The shadow pictures of the units and items: each lies where its type has it from the point its owner stands on. */
export function shadowsOf(things: readonly PlacedThing[]): Decal[] {
  return things.flatMap(({ x, y, shadow }) =>
    shadow
      ? {
          picture: shadow.texture,
          left: x - shadow.x,
          bottom: y - shadow.y,
          width: shadow.width,
          height: shadow.height,
        }
      : [],
  );
}

/** The pictures the buildings lay on the ground, their middles under them. */
export function pavingOf(things: readonly PlacedThing[]): Decal[] {
  return things.flatMap(({ x, y, under }) =>
    under
      ? {
          picture: under.texture,
          left: x - under.half,
          bottom: y - under.half,
          width: under.half * 2,
          height: under.half * 2,
        }
      : [],
  );
}

/** How many numbers a corner has: its column and row, and where it lies in the picture (right and down, 0 to 1). */
const cornerFloats = 4;

/** A tile's corners in the order of its two triangles, which the ground splits from its lower right to its upper left. */
const triangles = [
  [0, 0],
  [1, 0],
  [0, 1],
  [0, 1],
  [1, 0],
  [1, 1],
] as const;

/** The corners of the tiles under each picture that have a flag, by picture: the ground's as it is drawn, or the water's. */
export function decalCorners(
  decals: readonly Decal[],
  terrain: Terrain,
  flag: number = drawn,
): Map<string, Float32Array> {
  const across = Math.max(terrain.columns - 1, 0);
  const up = Math.max(terrain.rows - 1, 0);
  const byPicture = new Map<string, number[]>();
  for (const { picture, left, bottom, width, height } of decals) {
    const corners = byPicture.get(picture) ?? [];
    byPicture.set(picture, corners);
    const tile = (at: number, from: number) => (at - from) / tileSize;
    const first = Math.max(Math.floor(tile(left, terrain.left)), 0);
    const last = Math.min(Math.ceil(tile(left + width, terrain.left)), across);
    const lowest = Math.max(Math.floor(tile(bottom, terrain.bottom)), 0);
    const highest = Math.min(Math.ceil(tile(bottom + height, terrain.bottom)), up);
    for (let row = lowest; row < highest; row++) {
      for (let column = first; column < last; column++) {
        if (((terrain.tiles[row * across + column] ?? 0) & flag) === 0) continue;
        for (const [right, above] of triangles) {
          const x = terrain.left + (column + right) * tileSize;
          const y = terrain.bottom + (row + above) * tileSize;
          corners.push(column + right, row + above, (x - left) / width, 1 - (y - bottom) / height);
        }
      }
    }
  }
  return new Map([...byPicture].map(([picture, corners]) => [picture, Float32Array.from(corners)]));
}

const vertex = `#version 300 es
precision highp float;
precision highp int;
precision highp sampler2D;
layout(location = 0) in vec4 corner;
uniform mat4 viewProjection;
uniform sampler2D heights;
uniform sampler2D slopes;
uniform sampler2D surface;
uniform vec2 origin;
uniform bool pbr;
uniform bool onWater;
uniform float strength;
out vec2 uv;
out float strong;
out vec3 normal;
out vec3 light;
out vec3 world;
${waterColorGlsl}
${vertexLightGlsl}
${steepenedGlsl}
void main() {
  ivec2 c = ivec2(corner.xy);
  float z = texelFetch(heights, c, 0).r;
  strong = strength;
  if (onWater) {
    float level = texelFetch(surface, c, 0).r;
    strong *= waterColor(level - z).a;
    z = level;
  }
  normal = normalize(vec3(texelFetch(slopes, c, 0).rg, ${tileSize * 2}.0));
  light = vertexLight(normal);
  if (pbr) normal = steepened(normal);
  uv = corner.zw;
  world = vec3(origin + vec2(c) * ${tileSize}.0, z);
  gl_Position = viewProjection * vec4(world, 1.0);
}`;

const fragment = `#version 300 es
precision highp float;
in vec2 uv;
in float strong;
in vec3 normal;
in vec3 light;
in vec3 world;
uniform sampler2D picture;
uniform sampler2D bumps;
uniform sampler2D gloss;
uniform bool mapped;
out vec4 color;
${litGlsl}
void main() {
  vec4 texel = texture(picture, uv, terrainBias());
  if (any(lessThan(uv, vec2(0.0))) || any(greaterThan(uv, vec2(1.0)))) discard;
  vec3 rgb = texel.rgb;
  if (!pbr) {
    rgb = litTerrain(rgb, light, world);
  } else {
    vec3 n = normalize(normal);
    if (mapped) {
      // The picture's right is the east, and the normal map's green its top, the north.
      vec3 east = normalize(vec3(1.0, 0.0, 0.0) - n * n.x);
      vec2 slope = texture(bumps, uv).rg * 2.0 - 1.0;
      vec3 bumped = normalize(east * slope.x + cross(n, east) * slope.y
        + n * sqrt(max(1.0 - dot(slope, slope), 0.0)));
      vec4 finish = texture(gloss, uv);
      rgb = litBySky(rgb, finish.g, finish.b, bumped, world);
    } else {
      rgb = litRough(rgb, n, world);
    }
    rgb = outside(rgb, world);
  }
  color = vec4(onCanvas(overlaid(shown(rgb, world), world)), texel.a * strong);
}`;

const sources = shaders(vertex, fragment);

/** What a picture is drawn with: its colours and, beside a Reforged one, its slopes and its roughness and metal. */
export type DecalKind = "picture" | "bumps" | "gloss";

/** The texture units a picture's textures are bound to. */
const units: Record<DecalKind, number> = { picture: 0, bumps: 1, gloss: 2 };
const heightsUnit = 3;
const slopesUnit = 4;
const surfaceUnit = 5;

/** The uniforms of its program. */
const decalUniforms = [
  "viewProjection",
  "heights",
  "slopes",
  "surface",
  "onWater",
  "strength",
  ...waterColorUniforms,
  "origin",
  "mapped",
  "picture",
  "bumps",
  "gloss",
  ...lightingUniforms,
] as const;

type Laid = { picture: string; vao: WebGLVertexArrayObject; buffer: WebGLBuffer; count: number };

export class DecalLayer {
  private readonly program: WebGLProgram;
  private readonly uniforms: UniformsIn<typeof decalUniforms>;
  private laid: Laid[] = [];
  /** The pictures loaded, by path: they stay when others are laid. */
  private readonly loaded = new Map<string, Partial<Record<DecalKind, WebGLTexture>>>();

  /**
   * @param strength How much of its pictures' alpha counts.
   * @param water The water its pictures lie on; null for the ground.
   */
  constructor(
    private readonly gl: WebGL2RenderingContext,
    private readonly land: Land,
    private readonly strength = 1,
    private readonly water: WaterLook | null = null,
  ) {
    this.program = program(gl, sources);
    this.uniforms = uniformsOf(gl, this.program, decalUniforms);
  }

  /** Lays pictures in place of those it laid before. */
  lay(decals: readonly Decal[]): void {
    const { gl } = this;
    const { terrain } = this.land;
    this.lift();
    for (const [picture, corners] of decalCorners(decals, terrain, this.water ? wet : drawn)) {
      const vao = gl.createVertexArray();
      gl.bindVertexArray(vao);
      const buffer = gl.createBuffer();
      gl.bindBuffer(gl.ARRAY_BUFFER, buffer);
      gl.bufferData(gl.ARRAY_BUFFER, corners, gl.STATIC_DRAW);
      gl.enableVertexAttribArray(0);
      gl.vertexAttribPointer(0, cornerFloats, gl.FLOAT, false, 0, 0);
      gl.bindVertexArray(null);
      this.laid.push({ picture, vao, buffer, count: corners.length / cornerFloats });
    }
  }

  /** The pictures it waits for: those laid that are not loaded. */
  get wanted(): string[] {
    return this.laid.map(({ picture }) => picture).filter((picture) => !this.loaded.has(picture));
  }

  /** Takes a picture's textures. */
  take(picture: string, textures: Partial<Record<DecalKind, WebGLTexture>>): void {
    // A picture asked for twice (by a load and by a change while it was on its way) keeps the first.
    if (this.loaded.has(picture)) this.drop(textures);
    else this.loaded.set(picture, textures);
  }

  draw(viewProjection: mat4, light: Lighting): void {
    const { gl, uniforms } = this;
    if (this.laid.length === 0) return;
    const { terrain, textures: land } = this.land;
    gl.useProgram(this.program);
    gl.uniformMatrix4fv(uniforms.viewProjection, false, viewProjection);
    gl.uniform2f(uniforms.origin, terrain.left, terrain.bottom);
    setLighting(gl, uniforms, light);
    const bind = (
      name: (typeof decalUniforms)[number],
      unit: number,
      texture: WebGLTexture | null,
    ) => {
      gl.uniform1i(uniforms[name], unit);
      bindTexture(gl, unit, texture);
    };
    bind("heights", heightsUnit, land.heights);
    bind("slopes", slopesUnit, land.slopes);
    gl.uniform1i(uniforms.onWater, this.water ? 1 : 0);
    gl.uniform1f(uniforms.strength, this.strength);
    if (this.water) {
      bind("surface", surfaceUnit, land.surface);
      setWaterColor(gl, uniforms, this.water);
    }
    gl.enable(gl.BLEND);
    gl.blendFunc(gl.SRC_ALPHA, gl.ONE_MINUS_SRC_ALPHA);
    gl.depthMask(false);
    // Over the ground, whose triangles these are.
    gl.enable(gl.POLYGON_OFFSET_FILL);
    gl.polygonOffset(-1, -1);
    // The water has no underside for them to lie on.
    if (this.water) gl.enable(gl.CULL_FACE);
    for (const { picture, vao, count } of this.laid) {
      const textures = this.loaded.get(picture);
      if (!textures?.picture) continue;
      const { bumps = null, gloss = null } = textures;
      bind("picture", units.picture, textures.picture);
      bind("bumps", units.bumps, bumps);
      bind("gloss", units.gloss, gloss);
      gl.uniform1i(uniforms.mapped, bumps && gloss ? 1 : 0);
      gl.bindVertexArray(vao);
      gl.drawArrays(gl.TRIANGLES, 0, count);
    }
    gl.disable(gl.CULL_FACE);
    gl.disable(gl.POLYGON_OFFSET_FILL);
    gl.depthMask(true);
    gl.disable(gl.BLEND);
    gl.bindVertexArray(null);
  }

  private lift(): void {
    for (const { vao, buffer } of this.laid) {
      this.gl.deleteVertexArray(vao);
      this.gl.deleteBuffer(buffer);
    }
    this.laid = [];
  }

  private drop(textures: Partial<Record<DecalKind, WebGLTexture>>): void {
    for (const texture of Object.values(textures)) dropTexture(this.gl, texture);
  }

  dispose(): void {
    this.lift();
    for (const textures of this.loaded.values()) this.drop(textures);
    this.loaded.clear();
  }
}
