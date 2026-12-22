/**
 * The ground: every tile a square between its four corners at their heights, drawn in one pass per ground texture,
 * lowest first, each pass only the tiles whose layers use that texture (an instanced draw). A tile's first layer is
 * drawn whole, the layers after it in their pieces' alpha over it. A tile under a cliff model is not drawn; one outside
 * the playable area is dimmed. WebGL2 cannot pick one of several samplers by a tile's texture, so each sheet keeps its
 * own texture: an array of its pieces (see cutPieces), compressed as the game's file has it, so a tile never samples
 * its neighbouring pieces (the seams between tiles). It is lit by the tileset's terrain light, a cliff's step left out of
 * its slope (see slopes); in Classic, the shadows World Editor baked into the map (war3map.shd) darken it and the
 * cliffs, softened between quarter tiles, as in the game.
 */
import type { mat4 } from "gl-matrix";
import { slopes, type Terrain, type TerrainTexture } from "../scene.ts";
import {
  type BakedShadows,
  type Lighting,
  lightingUniforms,
  litGlsl,
  outsideDim,
  setLighting,
  vertexLightGlsl,
} from "./lighting.ts";
import {
  byteTexture,
  floatTexture,
  maskTexture,
  program,
  updateByteTexture,
  updateFloatTexture,
} from "./program.ts";

import { plainArray } from "./textures.ts";
import { lineIndices } from "./wire.ts";

const vertex = `#version 300 es
precision highp float;
precision highp int;
precision highp usampler2D;
precision highp sampler2D;
layout(location = 0) in vec2 corner;
layout(location = 1) in uint tile;
layout(location = 2) in uint piece;
uniform mat4 viewProjection;
uniform sampler2D heights;
uniform sampler2D slopes;
uniform usampler2D flags;
uniform ivec2 size;
uniform vec2 origin;
out vec2 uv;
out vec3 normal;
out vec3 light;
out vec3 world;
flat out float layer;
flat out float whole;
flat out float dim;
${vertexLightGlsl}
void main() {
  int across = size.x - 1;
  ivec2 at = ivec2(int(tile) % across, int(tile) / across);
  ivec2 c = at + ivec2(corner);
  float z = texelFetch(heights, c, 0).r;
  normal = normalize(vec3(texelFetch(slopes, c, 0).rg, 256.0));
  light = vertexLight(normal);
  // The piece is its own layer; its top row is the tile's north edge.
  layer = float(piece & 255u);
  uv = vec2(corner.x, 1.0 - corner.y);
  whole = (piece >> 8) != 0u ? 1.0 : 0.0;
  dim = (texelFetch(flags, at, 0).r & 2u) != 0u ? ${outsideDim} : 1.0;
  world = vec3(origin + vec2(c) * 128.0, z);
  gl_Position = viewProjection * vec4(world, 1.0);
}`;

const fragment = `#version 300 es
precision highp float;
precision highp int;
precision highp sampler2DArray;
in vec2 uv;
in vec3 normal;
in vec3 light;
in vec3 world;
flat in float layer;
flat in float whole;
flat in float dim;
uniform sampler2DArray sheet;
out vec4 color;
${litGlsl}
void main() {
  vec4 texel = texture(sheet, vec3(uv, layer), terrainBias());
  vec3 rgb = fogged(litTerrain(texel.rgb, normal, light, world) * dim, world);
  color = vec4(overlaid(rgb, world), whole > 0.5 ? 1.0 : texel.a);
}`;

/** One texture's pass: its sheet and the tiles that use it, two numbers each (the tile, its piece and wholeness). */
type Pass = { texture: TerrainTexture; sheet: WebGLTexture; instances: WebGLBuffer; count: number };

export class GroundLayer {
  private readonly program: WebGLProgram;
  private readonly vao: WebGLVertexArrayObject;
  private readonly corners: WebGLBuffer;
  private readonly heights: WebGLTexture;
  private readonly slopes: WebGLTexture;
  private readonly flags: WebGLTexture;
  /** The baked Classic shadows, a texel a quarter tile. */
  readonly baked: BakedShadows;
  private readonly passes: Pass[];
  /** The edges of a tile's two triangles, made when wireframe is first drawn. */
  private wire: { buffer: WebGLBuffer; count: number } | null = null;
  private readonly uniforms: Record<string, WebGLUniformLocation | null>;

  constructor(
    private readonly gl: WebGL2RenderingContext,
    private readonly terrain: Terrain,
    textures: TerrainTexture[],
  ) {
    this.program = program(gl, vertex, fragment);
    this.uniforms = Object.fromEntries(
      [
        "viewProjection",
        "heights",
        "slopes",
        "flags",
        "size",
        "origin",
        "sheet",
        ...lightingUniforms,
      ].map((name) => [name, gl.getUniformLocation(this.program, name)]),
    );
    const across = Math.max(terrain.columns - 1, 0);
    const down = Math.max(terrain.rows - 1, 0);
    this.heights = floatTexture(gl, terrain.columns, terrain.rows, terrain.ground);
    this.slopes = floatTexture(gl, terrain.columns, terrain.rows, slopes(terrain), 2);
    this.flags = byteTexture(gl, across, down, 1, terrain.tiles);
    this.baked = {
      texture: maskTexture(gl, Math.max(across * 4, 1), Math.max(down * 4, 1), terrain.shadows),
      origin: [terrain.left, terrain.bottom],
      reach: [across * 128, down * 128],
    };
    this.vao = gl.createVertexArray();
    gl.bindVertexArray(this.vao);
    this.corners = gl.createBuffer();
    gl.bindBuffer(gl.ARRAY_BUFFER, this.corners);
    gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([0, 0, 1, 0, 0, 1, 1, 1]), gl.STATIC_DRAW);
    gl.enableVertexAttribArray(0);
    gl.vertexAttribPointer(0, 2, gl.FLOAT, false, 0, 0);
    gl.bindVertexArray(null);

    const grey = plainArray(gl, [128, 128, 128, 255]);
    this.passes = textures.map((texture) => ({
      texture,
      sheet: grey,
      instances: gl.createBuffer(),
      count: 0,
    }));
    this.fillPasses();
  }

  /** Draws the terrain's heights, layers and tiles' flags as they are now, after an edit changed them. */
  refresh(): void {
    const { gl, terrain } = this;
    updateFloatTexture(gl, this.heights, terrain.columns, terrain.rows, terrain.ground);
    updateFloatTexture(gl, this.slopes, terrain.columns, terrain.rows, slopes(terrain), 2);
    const across = Math.max(terrain.columns - 1, 0);
    const down = Math.max(terrain.rows - 1, 0);
    if (across > 0 && down > 0) updateByteTexture(gl, this.flags, across, down, terrain.tiles);
    this.fillPasses();
  }

  // Each texture's tiles: the tile's number and, packed, its piece and whether it is the tile's first layer.
  private fillPasses(): void {
    const { gl, terrain } = this;
    const tiles = Math.max(terrain.columns - 1, 0) * Math.max(terrain.rows - 1, 0);
    const lists = this.passes.map(() => [] as number[]);
    for (let tile = 0; tile < tiles; tile++) {
      if (((terrain.tiles[tile] ?? 0) & 1) === 0) continue; // under a cliff model
      for (let k = 0; k < 4; k++) {
        const texture = terrain.layers[tile * 8 + k * 2] ?? 255;
        if (texture === 255) break;
        const piece = terrain.layers[tile * 8 + k * 2 + 1] ?? 0;
        lists[texture]?.push(tile, piece | (k === 0 ? 256 : 0));
      }
    }
    this.passes.forEach((pass, index) => {
      gl.bindBuffer(gl.ARRAY_BUFFER, pass.instances);
      gl.bufferData(gl.ARRAY_BUFFER, new Uint32Array(lists[index] ?? []), gl.DYNAMIC_DRAW);
      pass.count = (lists[index]?.length ?? 0) / 2;
    });
  }

  /** Gives texture `index` its sheet once loaded. */
  setSheet(index: number, sheet: WebGLTexture): void {
    const pass = this.passes[index];
    if (pass) pass.sheet = sheet;
  }

  /** The sheets the passes are waiting for, by texture number. */
  get wanted(): TerrainTexture[] {
    return this.passes.map((pass) => pass.texture);
  }

  draw(viewProjection: mat4, light: Lighting): void {
    const { gl, terrain } = this;
    gl.useProgram(this.program);
    gl.bindVertexArray(this.vao);
    gl.uniformMatrix4fv(this.uniforms.viewProjection ?? null, false, viewProjection);
    gl.uniform2i(this.uniforms.size ?? null, terrain.columns, terrain.rows);
    gl.uniform2f(this.uniforms.origin ?? null, terrain.left, terrain.bottom);
    setLighting(gl, this.uniforms, light);
    gl.activeTexture(gl.TEXTURE0);
    gl.bindTexture(gl.TEXTURE_2D, this.heights);
    gl.uniform1i(this.uniforms.heights ?? null, 0);
    gl.activeTexture(gl.TEXTURE1);
    gl.bindTexture(gl.TEXTURE_2D, this.flags);
    gl.uniform1i(this.uniforms.flags ?? null, 1);
    gl.uniform1i(this.uniforms.sheet ?? null, 2);
    gl.activeTexture(gl.TEXTURE4);
    gl.bindTexture(gl.TEXTURE_2D, this.slopes);
    gl.uniform1i(this.uniforms.slopes ?? null, 4);
    const wire = light.wireframe ? this.wireLines() : null;
    gl.enable(gl.BLEND);
    gl.blendFunc(gl.SRC_ALPHA, gl.ONE_MINUS_SRC_ALPHA);
    gl.depthFunc(gl.LEQUAL);
    for (const pass of this.passes) {
      if (pass.count === 0) continue;
      gl.activeTexture(gl.TEXTURE2);
      gl.bindTexture(gl.TEXTURE_2D_ARRAY, pass.sheet);
      gl.bindBuffer(gl.ARRAY_BUFFER, pass.instances);
      gl.enableVertexAttribArray(1);
      gl.vertexAttribIPointer(1, 1, gl.UNSIGNED_INT, 8, 0);
      gl.vertexAttribDivisor(1, 1);
      gl.enableVertexAttribArray(2);
      gl.vertexAttribIPointer(2, 1, gl.UNSIGNED_INT, 8, 4);
      gl.vertexAttribDivisor(2, 1);
      if (wire) gl.drawElementsInstanced(gl.LINES, wire.count, gl.UNSIGNED_SHORT, 0, pass.count);
      else gl.drawArraysInstanced(gl.TRIANGLE_STRIP, 0, 4, pass.count);
    }
    gl.bindVertexArray(null);
  }

  // The strip's corners as lines, bound to the vertex array in use (which keeps it).
  private wireLines(): { buffer: WebGLBuffer; count: number } {
    const { gl } = this;
    if (this.wire) {
      gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, this.wire.buffer);
      return this.wire;
    }
    const lines = lineIndices([0, 1, 2, 2, 1, 3]);
    this.wire = { buffer: gl.createBuffer(), count: lines.length };
    gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, this.wire.buffer);
    gl.bufferData(gl.ELEMENT_ARRAY_BUFFER, lines, gl.STATIC_DRAW);
    return this.wire;
  }

  dispose(): void {
    const { gl } = this;
    if (this.wire) gl.deleteBuffer(this.wire.buffer);
    for (const pass of this.passes) {
      gl.deleteBuffer(pass.instances);
      gl.deleteTexture(pass.sheet);
    }
    gl.deleteBuffer(this.corners);
    gl.deleteTexture(this.heights);
    gl.deleteTexture(this.slopes);
    gl.deleteTexture(this.flags);
    gl.deleteTexture(this.baked.texture);
    gl.deleteVertexArray(this.vao);
    gl.deleteProgram(this.program);
  }
}
