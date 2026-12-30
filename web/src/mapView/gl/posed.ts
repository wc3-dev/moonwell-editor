/**
 * How the copies of a model stand in the animation's frame of the moment, on the card: what the shader that draws them
 * (modelShader.ts) and the one that draws their shadows (castPass.ts) have in common, and what they are given for it.
 */
import type { mat3, mat4 } from "gl-matrix";
import { groundRules } from "../../bridge/index.ts";
import { facing } from "../model/nodes.ts";
import type { Terrain } from "../terrain.ts";
import { copyGlsl, copyUniforms, copyUnits, type Room, setCopies } from "./copies.ts";
import type { StoredModel } from "./modelStore.ts";
import { setCorners } from "./tileStrips.ts";
import { bindTexture, type UniformsIn } from "./uniforms.ts";

const { tileSize } = groundRules;

/** The places of a vertex's data among the attributes. */
export const attributes = {
  position: 0,
  normal: 1,
  coordinates: 2,
  moreCoordinates: 3,
  tangent: 4,
  bones: 5,
  weights: 6,
};

/** The texture units the layers' textures and the models' frames are bound to. */
export const modelUnits = {
  diffuse: 0,
  relief: 1,
  orm: 2,
  looks: 3,
  normalMap: 4,
  emissive: 5,
  poses: 6,
  normals: 9,
} as const;

/**
 * What a layer of a geoset is, a bit each, together in one number: with a uniform of its own for each, setting them took a
 * quarter of a picture's time (measured 2026-12-23).
 */
export const is = {
  /** Its geoset blends over what is there. */
  faded: 1,
  /** A cliff whose normals are joined. */
  joined: 2,
  /** Its texture goes by its second coordinates. */
  second: 4,
  unshaded: 8,
  unfogged: 16,
  hd: 32,
  /** It has a normal map, a map of its roughness and metal, one of its own light, and shade baked into that. */
  mapped: 64,
  glossy: 128,
  glowing: 256,
  baked: 512,
  /** Its colour is the team's, or the team's glow. */
  team: 1024,
  glow: 2048,
} as const;

/** The uniforms `posedGlsl` reads. */
export const posedUniforms = [
  ...copyUniforms,
  "viewProjection",
  "camera",
  "poses",
  "looks",
  "relief",
  "model",
  "pace",
  "part",
  "size",
  "origin",
] as const;

/**
 * How a vertex of a copy stands, for the shader that draws it and the one that draws its shadow (castPass.ts):
 * `vec4 posed(inout vec3 n, inout vec3 t)`: where it is, its normal and tangent turned as its bones are, by the animation's
 * frame; it comes first, since it finds the copy (copies.ts) and the frame; `vec4 framed(sampler2D from, int x)`: a texel of
 * the animation at that frame; `vec2 moved(vec2 at)`: where its layer's texture is read; `bool is(int what)`: whether that
 * layer is one of `is`.
 */
export const posedGlsl = `
layout(location = ${attributes.position}) in vec3 position;
layout(location = ${attributes.bones}) in uvec4 bones;
layout(location = ${attributes.weights}) in vec4 weights;
uniform mat4 viewProjection;
uniform mat3 camera; // toward the eye, right and up
uniform sampler2D poses;
uniform sampler2D looks;
uniform sampler2D relief;
uniform ivec4 model; // the texels a bone has, none for bones that keep still; its frames; the rows from one to the next, none where it does not go evenly; whether it is a cliff
uniform vec3 pace; // how many frames a second, how strong it is drawn, and how many seconds its loop has gone on
uniform ivec4 part; // where its geoset's and its layer's looks are, how it blends, and what it is
uniform ivec2 size;
uniform vec2 origin;
${copyGlsl}
bool is(int what) {
  return (part.w & what) != 0;
}
// The rows the frame that the copy is at starts and ends by, and how far it is between them.
int now;
int next;
float share;
vec4 framed(sampler2D from, int x) {
  int last = textureSize(from, 0).y - 1;
  vec4 a = texelFetch(from, ivec2(x, min(now, last)), 0);
  return share > 0.0 ? mix(a, texelFetch(from, ivec2(x, min(next, last)), 0), share) : a;
}
mat4 bone(uint b) {
  int x = int(b) * model.x;
  return transpose(mat4(framed(poses, x), framed(poses, x + 1), framed(poses, x + 2), vec4(0.0, 0.0, 0.0, 1.0)));
}
vec3 turnedBy(vec4 turn, vec3 v) {
  return v + 2.0 * cross(turn.xyz, cross(turn.xyz, v) + turn.w * v);
}
// What turns a bone to the camera, one of nodes.ts's ways of facing it, as the copy's own axes have it: \`x\` is the last texel of
// the bone, how the node that faces it about one axis is turned itself.
mat3 toCamera(int x, int way) {
  mat3 own = mat3(copyMatrix);
  mat3 to = transpose(mat3(normalize(own[0]), normalize(own[1]), normalize(own[2]))) * camera;
  if (way == ${facing.full}) return to;
  vec4 turn = normalize(framed(poses, x));
  bvec3 round = equal(ivec3(way), ivec3(${facing.roundX}, ${facing.roundY}, ${facing.roundZ}));
  vec3 axis = turnedBy(turn, vec3(round));
  vec3 ahead = turnedBy(turn, round.x ? vec3(0.0, 1.0, 0.0) : vec3(1.0, 0.0, 0.0));
  vec3 wanted = to[0] - dot(to[0], axis) * axis;
  if (dot(wanted, wanted) < 1e-6) return mat3(1.0);
  wanted = normalize(wanted);
  return mat3(wanted, cross(axis, wanted), axis) * transpose(mat3(ahead, cross(axis, ahead), axis));
}
vec4 posed(inout vec3 n, inout vec3 t) {
  takeCopy();
  bool cliff = model.w != 0;
  // Each copy starts at its own point of the loop, by its number (a cliff's is only its copy's).
  float at = pace.z * pace.x + (cliff ? 0.0 : fract(copyNumber * 0.618034)) * float(model.y);
  now = int(floor(at)) % model.y;
  share = model.z != 0 ? fract(at) : 0.0;
  now *= max(model.z, 1);
  next = now + 1;
  vec3 p = position;
  if (model.x > 0) {
    mat4 s = mat4(0.0);
    float total = 0.0;
    for (int i = 0; i < 4; i++) {
      if (weights[i] > 0.0) {
        s += bone(bones[i]) * weights[i];
        total += weights[i];
      }
    }
    if (total > 0.0) {
      s /= total;
      p = (s * vec4(p, 1.0)).xyz;
      n = mat3(s) * n;
      t = mat3(s) * t;
      int own = int(bones[0]) * model.x;
      vec4 about = model.x > 3 ? framed(poses, own + 3) : vec4(0.0);
      if (about.w > 0.5) {
        mat3 turn = toCamera(own + 4, int(about.w + 0.5));
        p = about.xyz + turn * (p - about.xyz);
        n = turn * n;
        t = turn * t;
      }
    }
  }
  vec4 world = copyMatrix * vec4(p, 1.0);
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
  n = mat3(copyMatrix) * n;
  t = mat3(copyMatrix) * t;
  return world;
}
// Where a layer's texture is read, moved as its look says.
vec2 moved(vec2 at) {
  return vec2(dot(framed(looks, part.y + 1).xyz, vec3(at, 1.0)), dot(framed(looks, part.y + 2).xyz, vec3(at, 1.0)));
}`;

/** What the copies of a frame stand by. */
export type PosedFrame = {
  viewProjection: mat4;
  /** The camera's axes, toward the eye, right and up. */
  camera: mat3;
  /** The clock, in seconds. */
  time: number;
  terrain: Pick<Terrain, "columns" | "rows" | "left" | "bottom">;
  /** The ground's heights without cliff levels, which cliffs stand on. */
  relief: WebGLTexture;
};

/** Sets what `posedGlsl` goes by in a frame, on the program in use. */
export function setPosedFrame(
  gl: WebGL2RenderingContext,
  uniforms: UniformsIn<typeof posedUniforms>,
  { viewProjection, camera, terrain, relief }: PosedFrame,
): void {
  gl.uniformMatrix4fv(uniforms.viewProjection, false, viewProjection);
  gl.uniformMatrix3fv(uniforms.camera, false, camera);
  setCorners(gl, uniforms, terrain);
  for (const name of ["poses", "looks", "relief"] as const) {
    gl.uniform1i(uniforms[name], modelUnits[name]);
  }
  gl.uniform1i(uniforms.copies, copyUnits.copies);
  gl.uniform1i(uniforms.list, copyUnits.list);
  bindTexture(gl, modelUnits.relief, relief);
}

/** Which copies of a model are drawn, and how. */
export type Standing = {
  stored: StoredModel;
  /** What its batch's copies are, and which of them are seen (copies.ts). */
  copies: WebGLTexture;
  room: Room;
  cliff: boolean;
  /** How strong it is drawn. */
  strength: number;
};

/** Has the program in use draw copies of a model by its animation, at a time by the clock in seconds. */
export function setPosedModel(
  gl: WebGL2RenderingContext,
  uniforms: UniformsIn<typeof posedUniforms>,
  { stored, copies, room, cliff, strength }: Standing,
  time: number,
): void {
  const { model, poses, looks } = stored;
  const { animation } = model;
  setCopies(gl, uniforms, copies, room);
  const { boneTexels, frames, rate, stride } = animation;
  gl.uniform4i(uniforms.model, poses ? boneTexels : 0, frames, stride, cliff ? 1 : 0);
  // Whole loops do not matter, and a small number stays exact: after some days the clock would go in steps that show.
  gl.uniform3f(uniforms.pace, rate, strength, time % (frames / rate));
  bindTexture(gl, modelUnits.looks, looks);
  if (!poses) return;
  bindTexture(gl, modelUnits.poses, poses);
}
