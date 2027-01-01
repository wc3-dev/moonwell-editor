/**
 * Draws the particles of models (model/emitters.ts), as the game's are where they were measured (3.0.1, the shore's foam).
 * Nothing is kept of a particle: every one of an emitter's places in its round has the time it is born at, the clock says how
 * old the one born last there is, and a number made from its copy, its place and its turn gives where it started, which way
 * and how fast. It starts from where its emitter was when it was born, and falls by the emitter's gravity.
 */
import type { mat3, mat4 } from "gl-matrix";
import type { MapEmitter } from "../model/emitters.ts";
import { blends, teamColorId, teamGlowId } from "../model/layers.ts";
import { blendAs, blendFogGlsl, glaringGlsl, shownGlsl } from "./blending.ts";
import { copyGlsl, copyUniforms, setCopies, setSheet } from "./copies.ts";
import { framesGlsl, framesOf } from "./frames.ts";
import {
  type Lighting,
  lightingUniforms,
  litGlsl,
  setLighting,
  vertexLightGlsl,
} from "./lighting.ts";
import { attributes, type Standing } from "./posed.ts";
import { program, shaders } from "./program.ts";
import { bindTexture, type UniformsIn, uniformsOf } from "./uniforms.ts";

/** How many rounds an emitter goes before its particles' numbers come again. */
const mostTurns = 4096;

/** What gives a particle its colour: a picture, the team's colour, or a picture's brightness in the team's colour. */
const paints = { texture: 0, team: 1, glow: 2 };

/** Numbers a corner of a particle has: its place in the order they are drawn, and whether it is its trail's. */
export const slotFloats = 2;

/** The corners of an emitter's particles, four each and four for each one's trail, and the triangles between them. */
export function particleCorners({ births, head, tail }: MapEmitter): {
  corners: Float32Array;
  indices: Uint16Array;
} {
  const parts = [...(head ? [0] : []), ...(tail ? [1] : [])];
  const corners: number[] = [];
  const indices: number[] = [];
  births.forEach((_, place) => {
    for (const part of parts) {
      const first = corners.length / slotFloats;
      for (let corner = 0; corner < 4; corner++) corners.push(place, part);
      indices.push(...[0, 1, 2, 2, 1, 3].map((corner) => first + corner));
    }
  });
  return { corners: Float32Array.from(corners), indices: Uint16Array.from(indices) };
}

export const particleVertex = `#version 300 es
precision highp float;
precision highp int;
precision highp sampler2D;
layout(location = ${attributes.position}) in vec2 slot;
uniform mat4 viewProjection;
uniform mat3 camera; // toward the eye, right and up
uniform ivec3 looks; // where its model's frames are (frames.ts)
uniform int look;
uniform int frames;
uniform int stride; // the rows from a frame to the next, none for one a frame that stands until then (posed.ts)
uniform float rate;
uniform float time;
uniform vec2 rounds; // how many have gone by, and how long one is
uniform float chance; // how likely each is to come
uniform bool apart;
uniform uint emitter;
uniform sampler2D births; // when in a round each is born, in order
uniform bool lies;
uniform bool line;
uniform bool follows;
uniform vec3 lifeMiddleTail;
uniform vec4 colors[3];
uniform vec3 sizes;
uniform vec3 pages[4];
uniform vec2 grid;
uniform bool upright;
uniform float rise; // how high over the emitter those that go up however it turns start
uniform bool effect; // whether it stands for one of Reforged's or Definitive Edition's
uniform float over;
uniform bool beneath;
uniform bool unshaded;
uniform bool unlit;
uniform bool pbr;
${vertexLightGlsl}
uniform ivec2 listed;
${copyGlsl}
${framesGlsl}
out vec2 vUv;
out vec4 vColor;
out vec3 vTeam;
out vec3 vWorld;
flat out float vNumber;
uint mixed(uint n) {
  n = (n ^ (n >> 16)) * 0x7feb352du;
  n = (n ^ (n >> 15)) * 0x846ca68bu;
  return n ^ (n >> 16);
}
uint state;
float random() {
  state = mixed(state + 0x9e3779b9u);
  return float(state >> 8) / 16777216.0;
}
// A texel of the emitter's look at a frame of the loop, which goes round.
vec4 lookAt(int texel, float frame) {
  int first = looks.x + look + texel;
  if (looks.z == 0) return frameTexel(first);
  frame = mod(frame, float(frames));
  int row = min(int(frame), frames - 1) * max(stride, 1);
  return mix(frameTexel(first + row * looks.y), frameTexel(first + (row + 1) % (looks.z + 1) * looks.y), fract(frame));
}
mat4 standing(float frame) {
  return transpose(mat4(lookAt(0, frame), lookAt(1, frame), lookAt(2, frame), vec4(0.0, 0.0, 0.0, 1.0)));
}
// How long after the clock a copy's loop starts, by its number, as its model's does (posed.ts). One in which nothing else moves has a
// single frame, and goes round with the emitter.
float aheadOf(float number, int frames, float rate, float round) {
  return fract(number * 0.618034) * (frames > 1 ? float(frames) / rate : round);
}
// The picture a particle shows a part of the way through a stretch of its life: from the first to the last, whichever is later, so
// many times over.
float pageAt(float part, float first, float last, float times) {
  float many = abs(last - first) + 1.0;
  return first + sign(last - first) * mod(floor(part * many * max(times, 1.0)), many);
}
// How much nearer an effect's particle counts as being than it is: as much as it says, by how large its thing is, so that it shines
// over that, or down to just over the ground that the thing stands on, for one so high over it that the camera looks down on so
// steeply.
float nearerBy(bool beneath, float over, float scale, float height, float steep) {
  return beneath ? (2.0 - height) / max(steep, 0.1) : over * scale;
}
// The depth of a place by its z and w: right before the camera for one that lies behind it.
float depthOf(float z, float w) {
  return w > 0.0 ? max(z / w, -1.0) : -1.0;
}
void main() {
  gl_Position = vec4(2.0, 2.0, 2.0, 1.0);
  takeCopy();
  float ahead = aheadOf(copyNumber, frames, rate, rounds.y);
  uint own = mixed(uint(copyNumber + 0.5) * 64u + emitter);
  state = own;
  float gone = rounds.x + (apart ? random() : ahead / rounds.y);
  float turn = floor(gone);
  float since = (gone - turn) * rounds.y;
  // The newest come first, so the oldest lie over them (seen in 3.0.1 on the plague's cloud): from the last one born in this
  // round back to its first, then those of the round before.
  int count = textureSize(births, 0).x;
  int next = 0;
  for (int last = count; next < last;) {
    int middle = (next + last) / 2;
    if (texelFetch(births, ivec2(middle, 0), 0).r <= since) next = middle + 1;
    else last = middle;
  }
  int place = (next - 1 - int(slot.x) + count) % count;
  if (place >= next) turn -= 1.0;
  float age = since - texelFetch(births, ivec2(place, 0), 0).r + (place >= next ? rounds.y : 0.0);
  float life = lifeMiddleTail.x;
  if (age >= life) return;
  uint first = (uint(int(turn)) & ${mostTurns - 1}u) * 2048u;
  state = own ^ mixed(first + 2047u);
  if (chance < 1.0 && random() >= chance) return;
  state = own ^ mixed(first + uint(place));

  float now = (time + ahead) * rate;
  float born = now - age * rate;
  vec4 gives = lookAt(3, born);
  vec2 more = lookAt(4, born).xy;
  float speed = gives.z * (1.0 + more.x * (random() * 2.0 - 1.0));
  float stray = gives.w * random();
  float round = 6.2831853 * random();
  if (line) stray = round < 3.1415927 ? stray : -stray;
  vec3 way = line ? vec3(0.0, sin(stray), cos(stray))
    : vec3(-sin(round) * sin(stray), cos(round) * sin(stray), cos(stray));
  vec3 from = vec3((random() - 0.5) * gives.x, (random() - 0.5) * gives.y, 0.0);
  mat4 whole = copyMatrix * standing(follows ? now : born);
  if (upright) {
    float grown = length(whole[0].xyz);
    whole = mat4(vec4(grown, 0.0, 0.0, 0.0), vec4(0.0, grown, 0.0, 0.0), vec4(0.0, 0.0, grown, 0.0), whole[3]);
    whole[3].z += rise * grown;
  }
  vec3 pull = follows ? mat3(whole) * vec3(0.0, 0.0, more.y) : vec3(0.0, 0.0, more.y * length(whole[2].xyz));
  vec3 velocity = mat3(whole) * way * speed;
  vec3 at = (whole * vec4(from, 1.0)).xyz + velocity * age - pull * (0.5 * age * age);
  velocity -= pull * age;

  float middle = lifeMiddleTail.y;
  float past = age / life;
  bool young = past < middle;
  float part = young ? past / middle : (past - middle) / max(1.0 - middle, 0.001);
  vColor = young ? mix(colors[0], colors[1], part) : mix(colors[1], colors[2], part);
  // A larger copy gives them off over more ground and faster, but no larger ones, but for an effect (seen in 3.0.1 on fires).
  float scale = length(copyMatrix[0].xyz);
  float grown = length(whole[0].xyz) / (effect ? 1.0 : max(scale, 0.001));
  float size = (young ? mix(sizes.x, sizes.y, part) : mix(sizes.y, sizes.z, part)) * grown;

  vec2 corner = vec2(gl_VertexID & 1, (gl_VertexID >> 1) & 1) * 2.0 - 1.0;
  bool trail = slot.y > 0.5;
  if (trail) {
    vec3 aside = cross(velocity, camera[0]);
    if (dot(aside, aside) < 1e-6) return;
    at += normalize(aside) * corner.x * size - (corner.y > 0.0 ? vec3(0.0) : velocity * lifeMiddleTail.z);
  } else if (lies) {
    if (dot(velocity.xy, velocity.xy) < 1e-6) return;
    vec2 on = normalize(velocity.xy);
    at.xy += (vec2(on.y, -on.x) * corner.x + on * corner.y) * size;
  } else {
    at += (camera[1] * corner.x + camera[2] * corner.y) * size;
  }

  vec3 run = pages[(trail ? 2 : 0) + (young ? 0 : 1)];
  float page = clamp(pageAt(part, run.x, run.y, run.z), 0.0, grid.x * grid.y - 1.0);
  vUv = (vec2(mod(page, grid.x), floor(page / grid.x)) + vec2(corner.x, -corner.y) * 0.5 + 0.5) / grid;
  if (!pbr && !unshaded && !unlit) vColor.rgb = vertexLit(vColor.rgb, vec3(0.0, 0.0, 1.0));
  vTeam = copyTeam;
  vWorld = at;
  vNumber = copyNumber;
  gl_Position = viewProjection * vec4(at, 1.0);
  // What shines over a thing, or from behind it, has the depth of another place in the same line.
  float nearer = nearerBy(beneath, over, scale, at.z - copyMatrix[3].z, camera[0].z);
  vec4 counts = viewProjection * vec4(at + camera[0] * nearer, 1.0);
  gl_Position.z = depthOf(counts.z, counts.w) * gl_Position.w;
}`;

const fragment = `#version 300 es
precision highp float;
precision highp int;
in vec2 vUv;
in vec4 vColor;
in vec3 vTeam;
in vec3 vWorld;
flat in float vNumber;
uniform sampler2D picture;
uniform int blend;
uniform int paint;
uniform bool unshaded;
uniform bool unfogged;
uniform bool picking;
uniform float strength;
uniform bool effect;
out vec4 color;
${litGlsl}
${blendFogGlsl}
${glaringGlsl}
${shownGlsl}
void main() {
  vec4 texel = paint == ${paints.team} ? vec4(1.0) : texture(picture, vUv);
  if (paint == ${paints.glow}) texel.rgb = vec3(most(texel.rgb));
  if (paint != ${paints.texture}) texel.rgb *= pbr ? linearOf(vTeam) : vTeam;
  if (blend == ${blends.key} && texel.a < 0.75) discard;
  float alpha = texel.a * vColor.a * strength;
  if (picking) {
    vec3 rgb = texel.rgb * vColor.rgb;
    if (alpha * shown(blend, leastOf(rgb), most(rgb)) < 0.1) discard;
    uint number = uint(vNumber + 0.5);
    color = vec4(float(number & 255u), float((number >> 8) & 255u), float((number >> 16) & 255u), 255.0) / 255.0;
    return;
  }
  vec3 rgb = texel.rgb * (pbr ? linearOf(vColor.rgb) : vColor.rgb);
  // The sun never reaches them there, whichever way they face: they are lit as what faces the ground is (measured in 3.0.1).
  if (pbr && !unshaded) rgb = litRough(rgb, vec3(0.0, 0.0, -1.0), vWorld);
  rgb = pbr ? thingOutside(rgb, vWorld) : thingDarkened(rgb, vWorld);
  // What multiplies fades to no change.
  if (blend == ${blends.modulate}) rgb = mix(vec3(1.0), rgb, alpha);
  if (blend == ${blends.modulate2x}) rgb = mix(vec3(0.5), rgb, alpha);
  rgb = blendFogged(blend, rgb, pbr ? linearOf(fogColor) : fogColor, unfogged ? 0.0 : fogHere(vWorld));
  if (pbr && !effect) rgb = glaring(blend, rgb, alpha);
  color = vec4(onCanvas(pbr ? srgbOf(rgb) : rgb), blend == ${blends.key} ? 1.0 : alpha);
}`;

const sources = shaders(particleVertex, fragment);

/** An emitter on the card: its corners, and its picture. */
export type DrawnEmitter = {
  emitter: MapEmitter;
  /** Its place among its model's, which its particles' numbers go by. */
  index: number;
  vao: WebGLVertexArrayObject;
  /** How many of its corners' indices there are. */
  count: number;
  picture: WebGLTexture;
  /** When in a round each of its particles is born. */
  births: WebGLTexture;
};

/** What the emitters of a frame are drawn with. */
export type ParticleFrame = {
  viewProjection: mat4;
  /** The camera's axes, toward the eye, right and up. */
  camera: mat3;
  /** The clock, in seconds. */
  time: number;
  /** The frames of all models (frames.ts), and what the layer's copies are (copies.ts). */
  frames: WebGLTexture | null;
  sheet: WebGLTexture | null;
  light: Lighting;
  /** Whether to draw them in the colours of their things' numbers. */
  picking: boolean;
};

const units = { picture: 0, births: 1, frameTexels: 3 };

/** The uniforms of its program. */
const particleUniforms = [
  "picture",
  "births",
  "frameTexels",
  "looks",
  ...copyUniforms,
  "viewProjection",
  "camera",
  "look",
  "frames",
  "stride",
  "rate",
  "time",
  "rounds",
  "chance",
  "apart",
  "emitter",
  "lies",
  "line",
  "follows",
  "lifeMiddleTail",
  "colors",
  "sizes",
  "pages",
  "grid",
  "effect",
  "upright",
  "rise",
  "over",
  "beneath",
  "blend",
  "paint",
  "unshaded",
  "unfogged",
  "picking",
  "strength",
  ...lightingUniforms,
] as const;

export class ParticlePass {
  private readonly program: WebGLProgram;
  private readonly uniforms: UniformsIn<typeof particleUniforms>;
  private time = 0;
  private picking = false;

  constructor(private readonly gl: WebGL2RenderingContext) {
    this.program = program(gl, sources);
    this.uniforms = uniformsOf(gl, this.program, particleUniforms);
  }

  /** Makes ready to draw emitters in a frame. */
  begin({ viewProjection, camera, time, frames, sheet, light, picking }: ParticleFrame): void {
    const { gl, uniforms } = this;
    this.time = time;
    this.picking = picking;
    gl.useProgram(this.program);
    gl.uniformMatrix4fv(uniforms.viewProjection, false, viewProjection);
    gl.uniformMatrix3fv(uniforms.camera, false, camera);
    gl.uniform1i(uniforms.picking, picking ? 1 : 0);
    setLighting(gl, uniforms, light);
    for (const name of ["picture", "births", "frameTexels"] as const) {
      gl.uniform1i(uniforms[name], units[name]);
    }
    bindTexture(gl, units.frameTexels, frames);
    setSheet(gl, uniforms, sheet);
  }

  /**
   * Has the emitters after go by a model's animation and give off its copies' particles: over what is there, minding its depth
   * but leaving none, unless they are picked.
   */
  use({ stored, first, room, strength }: Standing): void {
    const { gl, uniforms } = this;
    const { looks, model } = stored;
    const { frames, rate, stride } = model.animation;
    gl.useProgram(this.program);
    gl.depthMask(this.picking);
    gl.disable(gl.CULL_FACE);
    if (this.picking) gl.disable(gl.BLEND);
    gl.uniform1i(uniforms.frames, frames);
    gl.uniform1i(uniforms.stride, stride);
    gl.uniform1f(uniforms.strength, strength);
    gl.uniform1f(uniforms.rate, rate);
    // Whole loops do not matter, and a small number stays exact.
    gl.uniform1f(uniforms.time, this.time % (frames / rate));
    gl.uniform3i(uniforms.looks, ...framesOf(looks));
    setCopies(gl, uniforms, first, room);
  }

  /** Draws the particles of an emitter for `copies` of its model. */
  draw({ emitter, index, vao, count, picture, births }: DrawnEmitter, copies: number): void {
    const { gl, uniforms } = this;
    const { texture, round, chance, apart, life, midlife, tailLength, effect } = emitter;
    const named = { [teamColorId]: paints.team, [teamGlowId]: paints.glow }[texture.name];
    const paint = effect?.team ? paints.glow : named;
    gl.bindVertexArray(vao);
    bindTexture(gl, units.picture, picture);
    bindTexture(gl, units.births, births);
    gl.uniform1i(uniforms.look, emitter.look);
    gl.uniform2f(uniforms.rounds, (this.time / round) % mostTurns, round);
    gl.uniform1f(uniforms.chance, chance);
    gl.uniform1i(uniforms.apart, apart ? 1 : 0);
    gl.uniform1ui(uniforms.emitter, index);
    gl.uniform1i(uniforms.lies, emitter.flat ? 1 : 0);
    gl.uniform1i(uniforms.line, emitter.line ? 1 : 0);
    gl.uniform1i(uniforms.follows, emitter.follows ? 1 : 0);
    gl.uniform3f(uniforms.lifeMiddleTail, life, midlife, tailLength);
    gl.uniform4fv(uniforms.colors, emitter.colors);
    gl.uniform3fv(uniforms.sizes, emitter.sizes);
    gl.uniform3fv(uniforms.pages, emitter.pages);
    gl.uniform2fv(uniforms.grid, emitter.grid);
    gl.uniform1i(uniforms.effect, effect ? 1 : 0);
    gl.uniform1i(uniforms.upright, effect?.upright ? 1 : 0);
    gl.uniform1f(uniforms.rise, effect?.rise ?? 0);
    gl.uniform1f(uniforms.over, effect?.over ?? 0);
    gl.uniform1i(uniforms.beneath, effect?.beneath ? 1 : 0);
    gl.uniform1i(uniforms.blend, emitter.blend);
    gl.uniform1i(uniforms.paint, paint ?? paints.texture);
    gl.uniform1i(uniforms.unshaded, emitter.unshaded ? 1 : 0);
    gl.uniform1i(uniforms.unfogged, emitter.unfogged ? 1 : 0);
    if (!this.picking) blendAs(gl, emitter.blend);
    gl.drawElementsInstanced(gl.TRIANGLES, count, gl.UNSIGNED_SHORT, 0, copies);
  }
}
