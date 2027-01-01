/**
 * The water: a sheet over every tile with water at any of its corners, at each corner's own surface, the dry ones' too:
 * it dips under the ground there or stands over it (seen in 3.0.1). It is coloured by its depth over the ground between
 * the tileset's shallow and deep colours (as HiveWE has it: shallow from 10 to 64 deep, deep from 64 to 72). Classic
 * plays the water texture's frames at the tileset's rate, one picture a tile, its top to the south, half a mipmap sharper
 * than plain (seen in 3.0.1; `cells`, 2 in every row of Water.slk, is something else), its colour lit as flat ground
 * would be by the units' light, and only then cut off at white; three tilesets' is not lit at all (`look.lit`; both
 * measured in 3.0.1 on ten tilesets and a tinted map). It is black at the corners outside the playable area and on the
 * boundary, and blends to its colour over the tile. HD and Definitive Edition draw it as their shader does (read in
 * 3.0.1): the average colour of the texture's first frame, no brighter than the table's deepest colour, lit by the
 * water's own environment map, no brighter than half as much again as the colour above (measured in 3.0.1 with made-up
 * tables on four tilesets), over what lies behind it, bent by the waves and coloured more the deeper it is seen through; the sky
 * mirrored on top, and what stands by the water where the picture shows it. Two sizes of the game's water normal map
 * drift over it both ways, and the larger lifts its corners.
 * The map's HD water settings say how much of each.
 * Only its upper side is drawn, so where it dips under a lake it shows through it from some sides alone, and there over the tiles drawn
 * before only. They are drawn by blocks: in Classic the farthest first, in HD and Definitive Edition row by row from the map's bottom
 * left (all seen in 3.0.1, from sixteen sides).
 */
import type { mat4 } from "gl-matrix";
import { type CornerArea, groundRules, type HdWater, type WaterLook } from "../../bridge/index.ts";
import type { Terrain } from "../terrain.ts";
import { behindGlsl, behindUniforms, setBehind } from "./behind.ts";
import { argb, rgb } from "./color.ts";
import type { Land } from "./land.ts";
import {
  type Lighting,
  lightingUniforms,
  litGlsl,
  setLighting,
  vertexLightGlsl,
} from "./lighting.ts";
import { plainTexture, program, shaders } from "./program.ts";
import type { Target } from "./target.ts";
import { dropTexture } from "./textures.ts";
import { readCorners, readTiles, setCorners, tileCorners } from "./tileStrips.ts";
import { bindTexture, type UniformsIn, uniformsOf } from "./uniforms.ts";

const { tileSize, outside, wet } = groundRules;

/** The game's water normal map (HD and Definitive Edition), two channels. */
export const ripplesPath = "ReplaceableTextures\\Water\\Water_Normal.blp";

/** World Editor's own HD water settings, which a map saved before it had them is drawn by. */
const plainWater: HdWater = {
  minOpacity: 0,
  maxOpacity: 1,
  reflectivity: 0.1,
  emissivity: 0,
  edgeSoftness: 0.5,
  waves: 1,
  mirror: 1,
  rise: 20,
  color: null,
};

/**
 * The water texture's frames the view fetches, Water00 first: Classic's all, for water it plays; none for a map
 * without water; the first alone in HD and Definitive Edition (`pbr`), whose water only has its colour.
 */
export function waterFramePaths(look: WaterLook, wet: boolean, pbr: boolean): string[] {
  if (!wet) return [];
  return Array.from(
    { length: pbr ? 1 : Math.max(look.frames, 1) },
    (_, index) => `${look.texture}${String(index).padStart(2, "0")}.blp`,
  );
}

/**
 * Two numbers a corner: the water's surface (0 where no tile around has water, which nothing draws), and how much of its
 * light it has, none at the bottom left corner of a tile outside the playable area or on the boundary.
 * @param area Which corners to work out.
 * @param corners Where to write them.
 */
export function surfaceOf(
  terrain: Pick<Terrain, "columns" | "rows" | "water" | "tiles">,
  area: CornerArea,
  corners: Float32Array = new Float32Array(terrain.water.length * 2),
): Float32Array {
  const { columns, rows, water, tiles } = terrain;
  const across = columns - 1;
  for (let row = area.bottom; row <= area.top; row++) {
    for (let column = area.left; column <= area.right; column++) {
      const corner = row * columns + column;
      const z = water[corner] ?? 0;
      // The last corners, which no tile starts at, are as the ones before them.
      const tile = Math.min(row, rows - 2) * across + Math.min(column, across - 1);
      corners[corner * 2] = Number.isNaN(z) ? 0 : z;
      corners[corner * 2 + 1] = ((tiles[tile] ?? 0) & outside) === 0 ? 1 : 0;
    }
  }
  return corners;
}

/** Some of the tiles with water, by their numbers from the lowest, and the middle of the block they are in. */
export type WaterBlock = { x: number; y: number; tiles: number[] };

/** How many tiles a block has across and up. */
const blockTiles = 4;

/** The tiles with water at one of their corners, by the blocks they are in; the blocks row by row from the bottom left. */
export function waterBlocks({
  columns,
  left,
  bottom,
  tiles,
}: Pick<Terrain, "columns" | "left" | "bottom" | "tiles">): WaterBlock[] {
  const across = columns - 1;
  const blocksAcross = Math.ceil(across / blockTiles);
  const middle = (block: number, from: number) => from + (block + 0.5) * blockTiles * tileSize;
  const blocks: WaterBlock[] = [];
  for (const [tile, flags] of tiles.entries()) {
    if ((flags & wet) === 0) continue;
    const column = Math.floor((tile % across) / blockTiles);
    const row = Math.floor(tile / across / blockTiles);
    const at = row * blocksAcross + column;
    blocks[at] ??= { x: middle(column, left), y: middle(row, bottom), tiles: [] };
    blocks[at].tiles.push(tile);
  }
  return blocks.filter(Boolean);
}

/** The blocks as Classic draws them, the farthest from the eye first. */
export function farFirst(blocks: readonly WaterBlock[], eyeX: number, eyeY: number): WaterBlock[] {
  return blocks
    .map((block) => ({ block, far: (block.x - eyeX) ** 2 + (block.y - eyeY) ** 2 }))
    .sort((one, other) => other.far - one.far)
    .map(({ block }) => block);
}

/** The numbers of the blocks' tiles, one block after the other. */
export function tilesOf(blocks: readonly WaterBlock[]): Uint32Array<ArrayBuffer> {
  const numbers = new Uint32Array(blocks.reduce((sum, { tiles }) => sum + tiles.length, 0));
  let at = 0;
  for (const { tiles } of blocks) for (const tile of tiles) numbers[at++] = tile;
  return numbers;
}

/** The uniforms `waterColorGlsl` has. */
export const waterColorUniforms = [
  "shallowMin",
  "shallowMax",
  "deepMin",
  "deepMax",
  "mapTint",
] as const;

/**
 * `vec4 waterColor(float depth)`: the colour the tables give water so deep over the ground, as the map tints it, and how much it
 * hides; for a vertex shader with `pbr`.
 */
export const waterColorGlsl = `
uniform vec4 shallowMin;
uniform vec4 shallowMax;
uniform vec4 deepMin;
uniform vec4 deepMax;
uniform vec4 mapTint;
vec4 waterColor(float depth) {
  vec4 tint = depth <= 64.0 ? mix(shallowMin, shallowMax, max(depth - 10.0, 0.0) / 54.0)
    : mix(deepMin, deepMax, min(depth - 64.0, 8.0) / 8.0);
  // HD makes the table's colours half as bright again before the map tints them.
  if (pbr) tint.rgb = min(tint.rgb * 1.5, 1.0);
  return tint * mapTint;
}`;

/** Sets `waterColorGlsl`'s uniforms on the program in use. */
export function setWaterColor(
  gl: WebGL2RenderingContext,
  uniforms: UniformsIn<typeof waterColorUniforms>,
  look: WaterLook,
): void {
  gl.uniform4fv(uniforms.shallowMin, argb(look.shallowMin));
  gl.uniform4fv(uniforms.shallowMax, argb(look.shallowMax));
  gl.uniform4fv(uniforms.deepMin, argb(look.deepMin));
  gl.uniform4fv(uniforms.deepMax, argb(look.deepMax));
  gl.uniform4fv(uniforms.mapTint, argb(look.tint));
}

/** How much of the ripples' texture the larger and the smaller waves go by in a second. */
const drifts = [0.0035, 0.03] as const;

/** The depths by which HD's water has coloured what lies behind it, and has hidden it (measured in 3.0.1). */
const depths = [64, 72];

const vertex = `#version 300 es
precision highp float;
precision highp int;
precision highp sampler2D;
layout(location = 0) in vec2 corner;
layout(location = 1) in uint tile;
uniform mat4 viewProjection;
uniform sampler2D surface;
uniform sampler2D heights;
uniform ivec2 size;
uniform vec2 origin;
uniform bool pbr;
uniform bool unlit;
uniform bool keepsColor;
uniform sampler2D ripples;
uniform vec2 drift; // how far the larger and the smaller waves have gone, of one texture's length
uniform float rise;
${waterColorGlsl}
${vertexLightGlsl}
// How far a wave's slope leans to the texture's top.
float lean(vec2 at) {
  return 1.0 - 2.0 * textureLod(ripples, at, 0.0).g;
}
out vec2 uv;
out vec4 tint;
out vec3 world;
out float seen;
void main() {
  int across = size.x - 1;
  ivec2 at = ivec2(int(tile) % across, int(tile) / across);
  ivec2 c = at + ivec2(corner);
  vec2 here = texelFetch(surface, c, 0).rg;
  float z = here.x;
  tint = waterColor(z - texelFetch(heights, c, 0).r);
  if (!pbr && !unlit && !keepsColor) tint.rgb = vertexLit(tint.rgb, vec3(0.0, 0.0, 1.0));
  seen = here.y;
  world = vec3(origin + vec2(c) * ${tileSize}.0, z);
  uv = vec2(c); // the waves too go by tiles from the map's bottom left (measured in 3.0.1)
  if (pbr) {
    world.z += rise * (lean(uv * 0.014 + drift.x) + lean((uv + vec2(-0.5, 0.5)) * 0.014 - drift.x));
    tint.a += (tint.a * tint.a - tint.a) * 0.5;
  }
  gl_Position = viewProjection * vec4(world, 1.0);
}`;

/** Its fragment shader. */
export const waterFragment = `#version 300 es
precision highp float;
in vec2 uv;
in vec4 tint;
in vec3 world;
in float seen;
uniform sampler2D frame;
uniform sampler2D ripples;
uniform vec2 drift;
uniform vec4 opacity; // at the shore, in the deep, what it mirrors, its own light
uniform vec3 finish; // the depth its edge ends at, its waves, how bright a sky it mirrors
uniform vec4 ownColor; // instead of the texture's when the last says so
uniform vec4 deepMax;
uniform bool keepsColor; // Classic's water without light, black here (seen in 3.0.1)
uniform mat4 viewProjection;
out vec4 color;
${litGlsl}
${behindGlsl}
// The depths by which the water has coloured what lies behind it, and has hidden it.
const vec2 depths = vec2(${depths.join(".0, ")}.0);
vec3 wave(vec2 at) {
  vec2 xy = texture(ripples, at).rg * 2.0 - 1.0;
  return normalize(vec3(xy.x, -xy.y, sqrt(max(1.0 - dot(xy, xy), 0.0))));
}
// The way the surface faces: two sizes of waves, each drifting both ways; and their slope on the texture.
vec3 waves(out vec2 slope) {
  vec2 aside = uv + vec2(-0.5, 0.5);
  vec3 n = (wave(uv * 0.014 + drift.x) + wave(aside * 0.014 - drift.x)) * 0.5;
  n.xy += (wave(uv * 0.12 + drift.y) + wave(aside * 0.12 - drift.y)).xy * 0.5;
  n = normalize(n);
  slope = n.xy;
  float strong = clamp(min(tint.a * tint.a + 0.4, 1.0) * finish.y, 0.0, 1.0);
  n = normalize(mix(vec3(0.0, 0.0, 1.0), n, strong));
  return normalize(vec3(n.y, n.x, n.z)); // the texture's right is the north, its bottom the west
}
// The water's own colour: the map's, or its texture's, which the table's deepest colour, as it is, keeps from being brighter.
vec3 ownWater(vec3 body) {
  return ownColor.a > 0.5 ? body : min(body, deepMax.rgb);
}
// How far aside of a wave the shadow on it is looked up, in the shadows' picture, whose top is the north: over shallow
// water a slope toward the sun's right or its bottom so falls into the shadow of the ground (seen in 3.0.1).
vec3 shadowAside(vec2 slope) {
  vec3 sunward = -normalize(vec3(shadowMatrix[0].z, shadowMatrix[1].z, shadowMatrix[2].z));
  vec3 right = normalize(cross(vec3(0.0, 1.0, 0.0), sunward));
  return (right * slope.x - cross(sunward, right) * slope.y) * 460.0 * finish.y;
}
vec3 deepWater(vec3 body) {
  vec2 slope;
  vec3 n = waves(slope);
  vec3 v = normalize(eye - world);
  vec2 at = gl_FragCoord.xy / vec2(textureSize(behindColor, 0));
  float through = past(at, world);
  // What lies behind is seen a little aside, the more the deeper, but never anything in front of the water.
  vec3 bent = refract(v, n, 0.75188) - v;
  // The game's 0.02 and 0.004 of its canvas, as an angle, so no canvas changes it.
  vec2 aside = (viewProjection * vec4(bent, 0.0)).xy * vec2(0.0144, 0.00162) * clamp(through / 45.0, 0.0, 1.0);
  if (past(at + aside, world) < 0.0) aside = vec2(0.0);
  vec3 behind = behindAt(at + aside);
  float bentThrough = past(at + aside, world);

  float sun = max(dot(n, lightToward), 0.0) * sunlit(world + shadowAside(slope));
  vec3 light = lightOn(n, sun) * body + mirrorOn(vec3(0.0), 0.1675, n, v, sun);
  // Outside the playable area what it mirrors goes dark, its own colour by as much again, and what lies behind it stays as dark
  // as it was (measured in 3.0.1).
  vec3 left = waterOutside(vec3(1.0), world);
  light = keepsColor ? vec3(0.0) : min(light, ownColor.a > 0.5 ? vec3(1.0) : linearOf(tint.rgb)) * left * left;
  vec3 full = light * ownWater(body);

  float edge = smoothstep(0.0, 1.0, clamp(through / depths.y, 0.0, 1.0) / max(finish.x, 1e-4));
  vec2 deep = clamp(bentThrough * 0.55 / depths.yx, 0.0, 1.0);
  vec3 rgb;
  if (opacity.x > 0.0 || opacity.y < 1.0) {
    rgb = mix(behind, full, min(edge, mix(opacity.x, max(opacity.x, opacity.y), deep.x)));
  } else {
    rgb = mix(behind, light * behind * body, deep.y);
    rgb = mix(rgb, full, deep.x + (deep.x * deep.x - deep.x) * 0.25);
  }
  vec3 way = reflect(-v, n);
  float shine = edge * opacity.z;
  if (shine > 0.0) {
    vec4 near = mirroredAt(world, way, viewProjection);
    vec3 sky = texture(skyMirror, skyTurn * way).rgb * finish.z * left;
    rgb = mix(rgb, mix(sky, near.rgb, near.a), shine);
  }
  return rgb + body * opacity.w * edge * left;
}
// How much of its light Classic's water has, by its corners: all of it where the dark outside is not to show.
float cornerLight(float seen, float dark) {
  return 1.0 + (seen - 1.0) * dark;
}
void main() {
  if (pbr) {
    vec3 body = ownColor.a > 0.5 ? ownColor.rgb : textureLod(frame, vec2(0.0), 16.0).rgb;
    vec3 rgb = unlit ? ownWater(body) : deepWater(body);
    color = vec4(onCanvas(overlaid(shownPlain(rgb, world), world)), unlit ? tint.a : 1.0);
    return;
  }
  vec4 flow = texture(frame, uv, -0.5) * tint;
  color = vec4(overlaid(mix(flow.rgb * cornerLight(seen, darkShown.y), fogColor, fogHere(world)), world), flow.a);
}`;

const sources = shaders(vertex, waterFragment);

/** The uniforms of its program. */
const waterUniforms = [
  "viewProjection",
  "surface",
  "heights",
  "size",
  "origin",
  ...waterColorUniforms,
  "keepsColor",
  "frame",
  "ripples",
  "drift",
  "rise",
  "opacity",
  "finish",
  "ownColor",
  ...behindUniforms,
  ...lightingUniforms,
] as const;

export class WaterLayer {
  private readonly program: WebGLProgram;
  private readonly vao: WebGLVertexArrayObject;
  private readonly corners: WebGLBuffer;
  private readonly tiles: WebGLBuffer;
  private count = 0;
  private blocks: WaterBlock[] = [];
  /** The eye that Classic's blocks are in order for, null while they lie row by row. */
  private orderedFor: { x: number; y: number } | null = null;
  private readonly uniforms: UniformsIn<typeof waterUniforms>;
  /** The water texture's frames, as they load; the plain white stands in for one not loaded. */
  private readonly frames: (WebGLTexture | null)[];
  private readonly white: WebGLTexture;
  private ripples: WebGLTexture;
  /** The clock the water plays by, in seconds; the renderer sets it before each frame. */
  time = 0;

  constructor(
    private readonly gl: WebGL2RenderingContext,
    private readonly land: Land,
    /** How it looks. Another look may take its place as long as that has the same texture and frames. */
    public look: WaterLook,
    private readonly pbr: boolean,
  ) {
    this.program = program(gl, sources);
    this.uniforms = uniformsOf(gl, this.program, waterUniforms);
    this.white = plainTexture(gl, [255, 255, 255, 255]);
    this.frames = new Array(Math.max(look.frames, 1)).fill(null);
    this.ripples = plainTexture(gl, [128, 128, 255, 255]);

    this.corners = tileCorners(gl);
    this.tiles = gl.createBuffer();
    this.vao = gl.createVertexArray();
    gl.bindVertexArray(this.vao);
    readCorners(gl, this.corners);
    readTiles(gl, this.tiles);
    gl.bindVertexArray(null);
    this.fill();
  }

  /** Has it lie on the tiles with water at one of their corners, as they are now. */
  fill(): void {
    const { gl } = this;
    this.blocks = waterBlocks(this.land.terrain);
    this.orderedFor = null;
    const tiles = tilesOf(this.blocks);
    this.count = tiles.length;
    gl.bindBuffer(gl.ARRAY_BUFFER, this.tiles);
    gl.bufferData(gl.ARRAY_BUFFER, tiles, gl.DYNAMIC_DRAW);
  }

  // Has the blocks drawn in Classic's order for an eye there.
  private order(x: number, y: number): void {
    if (this.orderedFor?.x === x && this.orderedFor.y === y) return;
    const { gl } = this;
    this.orderedFor = { x, y };
    gl.bindBuffer(gl.ARRAY_BUFFER, this.tiles);
    gl.bufferSubData(gl.ARRAY_BUFFER, 0, tilesOf(farFirst(this.blocks, x, y)));
  }

  /** The water texture's frames the view fetches (see waterFramePaths). */
  get framePaths(): string[] {
    return waterFramePaths(this.look, this.count > 0, this.pbr);
  }

  setFrame(index: number, frame: WebGLTexture): void {
    if (index < 0 || index >= this.frames.length) return;
    dropTexture(this.gl, this.frames[index] ?? null);
    this.frames[index] = frame;
  }

  /** Whether there is water to draw. */
  get wet(): boolean {
    return this.count > 0;
  }

  /** Whether the water changes from frame to frame: there is some, and it plays its frames, or in HD and Definitive Edition has ripples. */
  get moving(): boolean {
    return this.count > 0 && (this.pbr || this.frames.length > 1);
  }

  // The frame to show now: the one the clock is at, else the nearest loaded before it, else white.
  private frameNow(): WebGLTexture {
    const at = Math.floor(this.time * this.look.rate) % this.frames.length;
    for (let back = 0; back < this.frames.length; back++) {
      const frame = this.frames[(at - back + this.frames.length) % this.frames.length];
      if (frame) return frame;
    }
    return this.white;
  }

  /** The water normal map, once it has loaded (HD and Definitive Edition). */
  setRipples(ripples: WebGLTexture): void {
    dropTexture(this.gl, this.ripples);
    this.ripples = ripples;
  }

  /** Draws the water in `light`; in HD and Definitive Edition over what is `behind` it, as it was copied last. */
  draw(viewProjection: mat4, light: Lighting, behind: Target | null): void {
    if (this.count === 0) return;
    const { gl, uniforms } = this;
    // Classic alone, whose water reads nothing from behind it, goes by the eye.
    if (!behind) this.order(light.eye[0] ?? 0, light.eye[1] ?? 0);
    gl.useProgram(this.program);
    gl.bindVertexArray(this.vao);
    gl.uniformMatrix4fv(uniforms.viewProjection, false, viewProjection);
    setCorners(gl, uniforms, this.land.terrain);
    this.setLook();
    if (behind) setBehind(gl, uniforms, behind, viewProjection);
    // The texture repeats, and a small number stays exact: after some days the clock would go in steps that show.
    const [large, small] = drifts.map((pace) => (this.time * pace) % 1) as [number, number];
    gl.uniform2f(uniforms.drift, large, small);
    setLighting(gl, uniforms, light);
    this.setTextures();
    gl.enable(gl.BLEND);
    gl.blendFunc(gl.SRC_ALPHA, gl.ONE_MINUS_SRC_ALPHA);
    gl.depthMask(false);
    gl.enable(gl.CULL_FACE);
    gl.drawArraysInstanced(gl.TRIANGLE_STRIP, 0, 4, this.count);
    gl.disable(gl.CULL_FACE);
    gl.depthMask(true);
    gl.bindVertexArray(null);
  }

  // Tells the program in use how the map has its water look.
  private setLook(): void {
    const { gl, uniforms, look } = this;
    setWaterColor(gl, uniforms, look);
    gl.uniform1i(uniforms.keepsColor, look.lit ? 0 : 1);
    const { color, ...hd } = look.hd ?? plainWater;
    gl.uniform1f(uniforms.rise, hd.rise);
    gl.uniform4f(uniforms.opacity, hd.minOpacity, hd.maxOpacity, hd.reflectivity, hd.emissivity);
    gl.uniform3f(uniforms.finish, hd.edgeSoftness, hd.waves, hd.mirror);
    const [red, green, blue] = rgb(color ?? 0);
    gl.uniform4f(uniforms.ownColor, red, green, blue, color === null ? 0 : 1);
  }

  private setTextures(): void {
    const { gl, uniforms } = this;
    const { surface, heights } = this.land.textures;
    const read = { surface, heights, frame: this.frameNow(), ripples: this.ripples };
    for (const [unit, name] of (["surface", "heights", "frame", "ripples"] as const).entries()) {
      bindTexture(gl, unit, read[name]);
      gl.uniform1i(uniforms[name], unit);
    }
  }

  dispose(): void {
    const { gl } = this;
    gl.deleteBuffer(this.corners);
    gl.deleteBuffer(this.tiles);
    for (const frame of this.frames) dropTexture(gl, frame);
    gl.deleteTexture(this.white);
    dropTexture(gl, this.ripples);
    gl.deleteVertexArray(this.vao);
  }
}
