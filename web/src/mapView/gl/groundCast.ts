/** Draws how far the ground is from the sun, for the shadows it casts in HD and Definitive Edition: each tile that shows its own ground, once. */
import type { mat4 } from "gl-matrix";
import { groundRules } from "../../bridge/index.ts";
import type { Land } from "./land.ts";
import { program, shaders } from "./program.ts";
import { readCorners, readTiles, setCorners } from "./tileStrips.ts";
import { bindTexture, type UniformsIn, uniformsOf } from "./uniforms.ts";

const { tileSize, drawn } = groundRules;

const vertex = `#version 300 es
precision highp float;
precision highp int;
precision highp sampler2D;
layout(location = 0) in vec2 corner;
layout(location = 1) in uint tile;
uniform mat4 viewProjection;
uniform sampler2D heights;
uniform ivec2 size;
uniform vec2 origin;
void main() {
  int across = size.x - 1;
  ivec2 c = ivec2(int(tile) % across, int(tile) / across) + ivec2(corner);
  gl_Position = viewProjection * vec4(origin + vec2(c) * ${tileSize}.0, texelFetch(heights, c, 0).r, 1.0);
}`;

const fragment = `#version 300 es
void main() {
}`;

const sources = shaders(vertex, fragment);
const uniforms = ["viewProjection", "heights", "size", "origin"] as const;

export class GroundCast {
  private readonly program: WebGLProgram;
  private readonly uniforms: UniformsIn<typeof uniforms>;
  private readonly vao: WebGLVertexArrayObject;
  private readonly tiles: WebGLBuffer;
  private count = 0;

  /** @param corners Those of a tile (`tileCorners`), which the ground has. */
  constructor(
    private readonly gl: WebGL2RenderingContext,
    private readonly land: Land,
    corners: WebGLBuffer,
  ) {
    this.program = program(gl, sources);
    this.uniforms = uniformsOf(gl, this.program, uniforms);
    this.vao = gl.createVertexArray();
    this.tiles = gl.createBuffer();
    gl.bindVertexArray(this.vao);
    readCorners(gl, corners);
    readTiles(gl, this.tiles);
    gl.bindVertexArray(null);
  }

  /** Has it be of the tiles as they are now. */
  fill(): void {
    const { gl } = this;
    const own: number[] = [];
    for (const [tile, flags] of this.land.terrain.tiles.entries())
      if ((flags & drawn) !== 0) own.push(tile);
    this.count = own.length;
    gl.bindBuffer(gl.ARRAY_BUFFER, this.tiles);
    gl.bufferData(gl.ARRAY_BUFFER, Uint32Array.from(own), gl.STATIC_DRAW);
  }

  draw(viewProjection: mat4): void {
    const { gl, uniforms } = this;
    const { terrain, textures } = this.land;
    gl.useProgram(this.program);
    gl.uniformMatrix4fv(uniforms.viewProjection, false, viewProjection);
    setCorners(gl, uniforms, terrain);
    gl.uniform1i(uniforms.heights, 0);
    bindTexture(gl, 0, textures.heights);
    gl.bindVertexArray(this.vao);
    gl.drawArraysInstanced(gl.TRIANGLE_STRIP, 0, 4, this.count);
    gl.bindVertexArray(null);
  }

  dispose(): void {
    this.gl.deleteBuffer(this.tiles);
    this.gl.deleteVertexArray(this.vao);
  }
}
