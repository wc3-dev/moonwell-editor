/**
 * The ground: every tile a square between its four corners at their heights, drawn in one pass per ground texture,
 * lowest first, each pass only the tiles whose layers use that texture (an instanced draw). A tile's first layer is
 * drawn whole, the layers after it in their pieces' alpha over it. Of a tile under a cliff model only its blight is
 * drawn, as the game does (seen in 3.0.1 in Classic; HD is not checked for it): with hard edges, and hidden by
 * the model wherever that is as high. WebGL2 cannot pick one of several samplers by a tile's texture, so each sheet keeps its
 * own texture: an array of its pieces (see cutPieces), compressed as the game's file has it, so a tile never samples
 * its neighbouring pieces (the seams between tiles). It is lit by the tileset's terrain light, a cliff's step left out of
 * its slope (see slopes); in Classic, the shadows World Editor baked into the map (war3map.shd) darken it and the
 * cliffs, softened between quarter tiles, as in the game (dark.ts). In HD and Definitive Edition each texture has a
 * normal map and one of roughness and metal beside it, pieces alike.
 */
import type { mat4 } from "gl-matrix";
import { groundRules, type TerrainTexture } from "../../bridge/index.ts";
import type { Land } from "./land.ts";
import {
  type Lighting,
  lightingUniforms,
  litGlsl,
  setLighting,
  steepenedGlsl,
  vertexLightGlsl,
} from "./lighting.ts";
import { program } from "./program.ts";
import { plainArray } from "./textures.ts";
import { lineIndices } from "./wire.ts";

const { tileSize, layers, noLayer, drawn } = groundRules;

/** Set beside a piece's number: the tile's first layer, drawn whole; and one under a cliff model, cut out hard. */
const wholeBit = 256;
const cutBit = 512;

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
uniform ivec2 size;
uniform vec2 origin;
out vec2 uv;
out vec3 normal;
out vec3 light;
out vec3 world;
flat out float layer;
flat out float whole;
flat out float cut;
uniform bool pbr;
${vertexLightGlsl}
${steepenedGlsl}
void main() {
  int across = size.x - 1;
  ivec2 at = ivec2(int(tile) % across, int(tile) / across);
  ivec2 c = at + ivec2(corner);
  float z = texelFetch(heights, c, 0).r;
  normal = normalize(vec3(texelFetch(slopes, c, 0).rg, ${tileSize * 2}.0));
  light = vertexLight(normal);
  if (pbr) normal = steepened(normal);
  // The piece is its own layer; its top row is the tile's north edge. Classic leaves out the outermost texel of 64 on
  // every side, HD nothing (measured in 3.0.1).
  layer = float(piece & 255u);
  float rim = pbr ? 0.0 : 1.0 / 64.0;
  uv = mix(vec2(rim), vec2(1.0 - rim), vec2(corner.x, 1.0 - corner.y));
  whole = (piece & ${wholeBit}u) != 0u ? 1.0 : 0.0;
  cut = (piece & ${cutBit}u) != 0u ? 1.0 : 0.0;
  // Under a cliff model, a hair lower, so the model hides it where the two are level: the models' flat parts lie up to
  // 0.4 above the lower level (they hide it) or below the upper one (it shows), as in the game.
  world = vec3(origin + vec2(c) * ${tileSize}.0, z - cut * 0.04);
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
flat in float cut;
uniform sampler2DArray sheet;
uniform sampler2DArray bumps;
uniform sampler2DArray gloss;
layout(location = 0) out vec4 color;
layout(location = 1) out vec4 way; // the way it faces (target.ts)
${litGlsl}
void main() {
  vec4 texel = texture(sheet, vec3(uv, layer), terrainBias());
  if (cut > 0.5 && texel.a < 0.02) discard;
  vec3 rgb = texel.rgb;
  float alpha = whole + cut > 0.5 ? 1.0 : texel.a;
  if (pbr) {
    // The piece's right is the east, and the normal map's green its top, the north.
    vec3 n = normalize(normal);
    vec3 east = normalize(vec3(1.0, 0.0, 0.0) - n * n.x);
    vec2 slope = texture(bumps, vec3(uv, layer)).rg * 2.0 - 1.0;
    vec3 bumped = normalize(east * slope.x + cross(n, east) * slope.y
      + n * sqrt(max(1.0 - dot(slope, slope), 0.0)));
    way = vec4(bumped * 0.5 + 0.5, alpha);
    vec4 finish = texture(gloss, vec3(uv, layer));
    rgb = outside(litBySky(rgb, finish.g, finish.b, bumped, world), world);
  } else {
    rgb = litTerrain(rgb, light, world);
  }
  rgb = onCanvas(overlaid(shown(rgb, world), world));
  // Under a cliff model there is no ground to fade into: the game's fades to black.
  if (cut > 0.5) rgb *= texel.a;
  color = vec4(rgb, alpha);
}`;

/** The ground alone, for how far it is from the sun: every tile that is drawn, once. */
const castVertex = `#version 300 es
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

const castFragment = `#version 300 es
void main() {
}`;

/** What a texture's pass reads its pieces from: its colours, and in HD and Definitive Edition its slopes and finish. */
export type SheetKind = "sheet" | "bumps" | "gloss";

/** One texture's pass: its sheets and the tiles that use it, two numbers each (the tile, its piece and wholeness). */
type Pass = {
  texture: TerrainTexture;
  sheets: Record<SheetKind, WebGLTexture>;
  instances: WebGLBuffer;
  count: number;
};

/** The texture units a pass's sheets are bound to. */
const sheetUnits: [SheetKind, number][] = [
  ["sheet", 2],
  ["bumps", 5],
  ["gloss", 6],
];

export class GroundLayer {
  private readonly program: WebGLProgram;
  private readonly vao: WebGLVertexArrayObject;
  private readonly corners: WebGLBuffer;
  private passes: Pass[] = [];
  /** Grey, level, and rough without metal: what a pass has until its texture's own have loaded. */
  private readonly plain: Record<SheetKind, WebGLTexture>;
  /** What draws the tiles that have a ground of their own for the shadows it casts; null in Classic, which has none. */
  private readonly casting: {
    program: WebGLProgram;
    uniforms: Record<string, WebGLUniformLocation | null>;
    vao: WebGLVertexArrayObject;
    tiles: WebGLBuffer;
    count: number;
  } | null;
  /** The edges of a tile's two triangles, made when wireframe is first drawn. */
  private wire: { buffer: WebGLBuffer; count: number } | null = null;
  private readonly uniforms: Record<string, WebGLUniformLocation | null>;

  constructor(
    private readonly gl: WebGL2RenderingContext,
    private readonly land: Land,
    textures: readonly TerrainTexture[],
    pbr: boolean,
  ) {
    this.program = program(gl, vertex, fragment);
    this.uniforms = Object.fromEntries(
      [
        "viewProjection",
        "heights",
        "slopes",
        "size",
        "origin",
        ...sheetUnits.map(([kind]) => kind),
        ...lightingUniforms,
      ].map((name) => [name, gl.getUniformLocation(this.program, name)]),
    );
    this.vao = gl.createVertexArray();
    gl.bindVertexArray(this.vao);
    this.corners = gl.createBuffer();
    gl.bindBuffer(gl.ARRAY_BUFFER, this.corners);
    gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([0, 0, 1, 0, 0, 1, 1, 1]), gl.STATIC_DRAW);
    gl.enableVertexAttribArray(0);
    gl.vertexAttribPointer(0, 2, gl.FLOAT, false, 0, 0);
    gl.bindVertexArray(null);

    this.plain = {
      sheet: plainArray(gl, [128, 128, 128, 255]),
      bumps: plainArray(gl, [128, 128, 255, 255]),
      gloss: plainArray(gl, [255, 230, 0, 0]),
    };
    this.casting = pbr ? this.madeToCast() : null;
    this.setTextures(textures);
  }

  /** Draws with these textures, in the order the tiles' layers count them. Those it has loaded already stay. */
  setTextures(textures: readonly TerrainTexture[]): void {
    const { gl, plain } = this;
    const had = new Map(this.passes.map(({ texture, sheets }) => [texture.path, sheets]));
    for (const { instances } of this.passes) gl.deleteBuffer(instances);
    this.passes = textures.map((texture) => ({
      texture,
      sheets: had.get(texture.path) ?? { ...plain },
      instances: gl.createBuffer(),
      count: 0,
    }));
    for (const { path } of textures) had.delete(path);
    for (const sheets of had.values()) this.dropSheets(sheets);
    this.fill();
  }

  /** Has it lie on the tiles as they are now. */
  fill(): void {
    this.fillPasses();
    this.fillCasting();
  }

  private madeToCast(): GroundLayer["casting"] {
    const { gl, corners } = this;
    const made = program(gl, castVertex, castFragment);
    const names = ["viewProjection", "heights", "size", "origin"];
    const vao = gl.createVertexArray();
    gl.bindVertexArray(vao);
    gl.bindBuffer(gl.ARRAY_BUFFER, corners);
    gl.enableVertexAttribArray(0);
    gl.vertexAttribPointer(0, 2, gl.FLOAT, false, 0, 0);
    const tiles = gl.createBuffer();
    gl.bindBuffer(gl.ARRAY_BUFFER, tiles);
    gl.enableVertexAttribArray(1);
    gl.vertexAttribIPointer(1, 1, gl.UNSIGNED_INT, 4, 0);
    gl.vertexAttribDivisor(1, 1);
    gl.bindVertexArray(null);
    return {
      program: made,
      uniforms: Object.fromEntries(names.map((name) => [name, gl.getUniformLocation(made, name)])),
      vao,
      tiles,
      count: 0,
    };
  }

  // The tiles that have a ground of their own.
  private fillCasting(): void {
    const { gl, casting, land } = this;
    if (!casting) return;
    const own: number[] = [];
    for (const [tile, flags] of land.terrain.tiles.entries())
      if ((flags & drawn) !== 0) own.push(tile);
    casting.count = own.length;
    gl.bindBuffer(gl.ARRAY_BUFFER, casting.tiles);
    gl.bufferData(gl.ARRAY_BUFFER, Uint32Array.from(own), gl.STATIC_DRAW);
  }

  // Each texture's tiles: the tile's number and, packed, its piece and how it is drawn.
  private fillPasses(): void {
    const { gl } = this;
    const { terrain } = this.land;
    const tiles = Math.max(terrain.columns - 1, 0) * Math.max(terrain.rows - 1, 0);
    const lists = this.passes.map(() => [] as number[]);
    for (let tile = 0; tile < tiles; tile++) {
      const covered = ((terrain.tiles[tile] ?? 0) & drawn) === 0; // by a cliff model
      for (let k = 0; k < layers; k++) {
        const texture = terrain.layers[(tile * layers + k) * 2] ?? noLayer;
        if (texture === noLayer) break;
        const piece = terrain.layers[(tile * layers + k) * 2 + 1] ?? 0;
        lists[texture]?.push(tile, piece | (covered ? cutBit : k === 0 ? wholeBit : 0));
      }
    }
    this.passes.forEach((pass, index) => {
      gl.bindBuffer(gl.ARRAY_BUFFER, pass.instances);
      gl.bufferData(gl.ARRAY_BUFFER, new Uint32Array(lists[index] ?? []), gl.STATIC_DRAW);
      pass.count = (lists[index]?.length ?? 0) / 2;
    });
  }

  /** Gives the texture of a path a sheet once that has loaded; one that it has already, or no longer needs, is dropped. */
  setSheet(path: string, sheet: WebGLTexture, kind: SheetKind = "sheet"): void {
    const waiting = this.passes.filter(
      ({ texture, sheets }) => texture.path === path && sheets[kind] === this.plain[kind],
    );
    if (waiting.length === 0) this.gl.deleteTexture(sheet);
    for (const { sheets } of waiting) sheets[kind] = sheet;
  }

  /** The paths of the textures that have not loaded. */
  get wanted(): string[] {
    const waiting = this.passes.filter(({ sheets }) => sheets.sheet === this.plain.sheet);
    return [...new Set(waiting.map(({ texture }) => texture.path))];
  }

  private dropSheets(sheets: Pass["sheets"]): void {
    for (const [kind, sheet] of Object.entries(sheets) as [SheetKind, WebGLTexture][])
      if (sheet !== this.plain[kind]) this.gl.deleteTexture(sheet);
  }

  draw(viewProjection: mat4, light: Lighting): void {
    const { gl } = this;
    const { terrain, textures } = this.land;
    gl.useProgram(this.program);
    gl.bindVertexArray(this.vao);
    gl.uniformMatrix4fv(this.uniforms.viewProjection ?? null, false, viewProjection);
    gl.uniform2i(this.uniforms.size ?? null, terrain.columns, terrain.rows);
    gl.uniform2f(this.uniforms.origin ?? null, terrain.left, terrain.bottom);
    setLighting(gl, this.uniforms, light);
    gl.activeTexture(gl.TEXTURE0);
    gl.bindTexture(gl.TEXTURE_2D, textures.heights);
    gl.uniform1i(this.uniforms.heights ?? null, 0);
    for (const [kind, unit] of sheetUnits) gl.uniform1i(this.uniforms[kind] ?? null, unit);
    gl.activeTexture(gl.TEXTURE4);
    gl.bindTexture(gl.TEXTURE_2D, textures.slopes);
    gl.uniform1i(this.uniforms.slopes ?? null, 4);
    const wire = light.wireframe ? this.wireLines() : null;
    gl.enable(gl.BLEND);
    gl.blendFunc(gl.SRC_ALPHA, gl.ONE_MINUS_SRC_ALPHA);
    gl.depthFunc(gl.LEQUAL);
    for (const pass of this.passes) {
      if (pass.count === 0) continue;
      for (const [kind, unit] of sheetUnits) {
        gl.activeTexture(gl.TEXTURE0 + unit);
        gl.bindTexture(gl.TEXTURE_2D_ARRAY, pass.sheets[kind]);
      }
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

  /** Draws how far the ground is from the sun, whose view this is; nothing in Classic. */
  cast(viewProjection: mat4): void {
    const { gl, casting } = this;
    if (!casting) return;
    const { terrain, textures } = this.land;
    const { uniforms } = casting;
    gl.useProgram(casting.program);
    gl.uniformMatrix4fv(uniforms.viewProjection ?? null, false, viewProjection);
    gl.uniform2i(uniforms.size ?? null, terrain.columns, terrain.rows);
    gl.uniform2f(uniforms.origin ?? null, terrain.left, terrain.bottom);
    gl.uniform1i(uniforms.heights ?? null, 0);
    gl.activeTexture(gl.TEXTURE0);
    gl.bindTexture(gl.TEXTURE_2D, textures.heights);
    gl.bindVertexArray(casting.vao);
    gl.drawArraysInstanced(gl.TRIANGLE_STRIP, 0, 4, casting.count);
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
    if (this.casting) {
      gl.deleteBuffer(this.casting.tiles);
      gl.deleteVertexArray(this.casting.vao);
      gl.deleteProgram(this.casting.program);
    }
    for (const { instances, sheets } of this.passes) {
      gl.deleteBuffer(instances);
      this.dropSheets(sheets);
    }
    for (const sheet of Object.values(this.plain)) gl.deleteTexture(sheet);
    gl.deleteBuffer(this.corners);
    gl.deleteVertexArray(this.vao);
    gl.deleteProgram(this.program);
  }
}
