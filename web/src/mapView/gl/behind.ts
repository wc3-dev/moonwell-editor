/**
 * What lies behind the water in HD and Definitive Edition, whose water bends it, fades into it by how deep it is seen
 * through and mirrors it: the picture drawn so far and its depth, as target.ts has copied them.
 */
import { mat4 } from "gl-matrix";
import type { Target } from "./target.ts";
import { bindTexture, type UniformsIn } from "./uniforms.ts";

/** The uniforms `depthGlsl` reads. */
export const depthUniforms = ["behindDepth", "behindBack"] as const;

/** The uniforms `behindGlsl` reads. */
export const behindUniforms = [...depthUniforms, "behindColor", "lookAlong"] as const;

/** The texture units the picture and its depth are bound to, in every program that reads them. */
const units = { color: 4, depth: 5 };

/**
 * `vec4 placeAt(ivec2 at)`: where what a pixel shows is, and how far along the camera's look; `bool emptyAt(ivec2 at)`:
 * whether it shows nothing.
 */
export const depthGlsl = `
uniform highp sampler2D behindDepth;
uniform mat4 behindBack;
vec4 placeAt(ivec2 at) {
  ivec2 size = textureSize(behindDepth, 0);
  at = clamp(at, ivec2(0), size - 1);
  float depth = texelFetch(behindDepth, at, 0).r;
  vec4 there = behindBack * vec4(vec3((vec2(at) + 0.5) / vec2(size), depth) * 2.0 - 1.0, 1.0);
  return vec4(there.xyz, 1.0) / there.w;
}
bool emptyAt(ivec2 at) {
  return texelFetch(behindDepth, at, 0).r == 1.0;
}`;

/** How much nearer, between two points a pixel or so apart, one surface may come for the mirrored ray to have met it. */
const steepest = 24;

/**
 * `vec3 behindAt(vec2 at)`: the picture's linear colour at a point of the canvas, 0 to 1 from its bottom left;
 * `float past(vec2 at, vec3 world)`: how much farther along the camera's look than `world` what lies there is;
 * `vec4 mirroredAt(vec3 from, vec3 way, mat4 viewProjection)`: the picture's linear colour where a ray from a point first
 * meets something in it, and how much it counts, none where it meets nothing. The ray goes as far across the picture as
 * the game's, half of it, meets what it passes by no more than the game's 2 units behind, and at its vanishing point
 * whatever is seen there, be it the empty beyond the map; it counts less the farther it goes and near the picture's edges,
 * and not at all where 500 units of it are less than a 64th of the picture, as in the game (read in its shader in 3.0.1).
 * It goes in coarse steps, halved where it meets something. `gameWide(mat4)`: how much of the game's canvas, at 16:9, one
 * of this one shows as large as this one.
 */
export const behindGlsl = `
${depthGlsl}
uniform sampler2D behindColor;
uniform vec3 lookAlong;
vec3 behindAt(vec2 at) {
  vec3 rgb = texelFetch(behindColor, clamp(ivec2(at * vec2(textureSize(behindColor, 0))),
    ivec2(0), textureSize(behindColor, 0) - 1), 0).rgb;
#ifdef LIGHT
  return rgb;
#else
  return linearOf(rgb);
#endif
}
float past(vec2 at, vec3 world) {
  ivec2 size = textureSize(behindDepth, 0);
  float depth = texelFetch(behindDepth, clamp(ivec2(at * vec2(size)), ivec2(0), size - 1), 0).r;
  vec4 there = behindBack * vec4(vec3(at, depth) * 2.0 - 1.0, 1.0);
  return dot(there.xyz / there.w - world, lookAlong);
}
// How far behind what lies at a point the ray is there, along the camera's look; nearness is one over its distance.
float hiddenBy(vec2 at, float nearness) {
  ivec2 size = textureSize(behindDepth, 0);
  float depth = texelFetch(behindDepth, clamp(ivec2(at * vec2(size)), ivec2(0), size - 1), 0).r;
  return 1.0 / nearness - 1.0 / (behindBack[2][3] * (depth * 2.0 - 1.0) + behindBack[3][3]);
}
vec2 gameWide(mat4 viewProjection) {
  mat4 rows = transpose(viewProjection);
  return vec2(1.389, 2.469) / vec2(length(rows[0].xyz), length(rows[1].xyz));
}
vec4 mirroredFrom(vec2 start, vec2 at, vec2 wide) {
  vec2 rim = min(at, 1.0 - at);
  return vec4(behindAt(at), min(1.0 - smoothstep(0.0, 0.6, length((at - start) * wide)),
    smoothstep(0.0, 0.08, min(rim.x, rim.y))));
}
vec4 mirroredAt(vec3 from, vec3 way, mat4 viewProjection) {
  vec4 a = viewProjection * vec4(from, 1.0);
  vec4 b = viewProjection * vec4(from + way * 500.0, 1.0);
  if (a.w == b.w || a.w < 1.0) return vec4(0.0); // the map from above has no distances
  if (b.w < 1.0) b = mix(a, b, (a.w - 1.0) / (a.w - b.w));
  // On the picture, one over the distance goes evenly.
  vec3 start = vec3(a.xy / a.w * 0.5 + 0.5, 1.0 / a.w);
  vec3 go = vec3(b.xy / b.w * 0.5 + 0.5, 1.0 / b.w) - start;
  vec2 wide = gameWide(viewProjection);
  vec2 across = abs(go.xy) * wide;
  if (max(across.x, across.y) * 64.0 < 1.0) return vec4(0.0);
  float vanishes = go.z < 0.0 ? start.z / -go.z : 1e9;
  float furthest = 0.5 / (across.x + across.y);
  float end = min(vanishes, furthest);
  vec2 pixels = abs(go.xy) * end * vec2(textureSize(behindDepth, 0));
  float steps = clamp(ceil(max(pixels.x, pixels.y)), 1.0, 96.0);
  bool before = true;
  for (float i = 1.0; i <= steps; i++) {
    float to = end * i / steps;
    vec3 p = start + go * to;
    if (any(lessThan(p.xy, vec2(0.0))) || any(greaterThan(p.xy, vec2(1.0)))) return vec4(0.0);
    bool passed = hiddenBy(p.xy, p.z) > 0.0;
    if (passed && before) {
      float since = end * (i - 1.0) / steps;
      for (int k = 0; k < 5; k++) {
        float mid = (since + to) * 0.5;
        vec3 q = start + go * mid;
        if (hiddenBy(q.xy, q.z) > 0.0) to = mid;
        else since = mid;
      }
      p = start + go * to;
      vec3 q = start + go * since;
      // A steep wall comes many units nearer from one pixel to the next; past an edge the ray goes on behind it.
      float behind = hiddenBy(p.xy, p.z);
      if (behind <= 2.0 || behind - hiddenBy(q.xy, q.z) < ${steepest}.0) return mirroredFrom(start.xy, p.xy, wide);
    }
    before = !passed;
  }
  return vanishes <= furthest ? mirroredFrom(start.xy, start.xy + go.xy * vanishes, wide) : vec4(0.0);
}`;

/** The way a view-projection matrix's camera looks, as a unit vector. */
function lookOf(viewProjection: mat4): number[] {
  const row = (at: number) => [0, 4, 8].map((column) => viewProjection[column + at] ?? 0);
  // Without perspective the last row is empty, and the depth's points along.
  const last = row(3);
  const along = Math.hypot(...last) < 1e-6 ? row(2) : last;
  const length = Math.hypot(...along) || 1;
  return along.map((part) => part / length);
}

/** Sets `depthGlsl`'s uniforms on the program in use, for what this view-projection matrix drew into `target`. */
export function setDepth(
  gl: WebGL2RenderingContext,
  uniforms: UniformsIn<typeof depthUniforms>,
  target: Pick<Target, "depth">,
  viewProjection: mat4,
): void {
  gl.uniform1i(uniforms.behindDepth, units.depth);
  bindTexture(gl, units.depth, target.depth);
  const back = mat4.invert(mat4.create(), viewProjection) ?? mat4.create();
  gl.uniformMatrix4fv(uniforms.behindBack, false, back);
}

/** Has the program in use read the copy of the colours drawn into `target` as `behindColor`. */
export function setDrawn(
  gl: WebGL2RenderingContext,
  uniforms: UniformsIn<readonly ["behindColor"]>,
  target: Pick<Target, "color">,
): void {
  gl.uniform1i(uniforms.behindColor, units.color);
  bindTexture(gl, units.color, target.color);
}

/** Sets `behindGlsl`'s uniforms on the program in use. */
export function setBehind(
  gl: WebGL2RenderingContext,
  uniforms: UniformsIn<typeof behindUniforms>,
  target: Pick<Target, "depth" | "color">,
  viewProjection: mat4,
): void {
  setDepth(gl, uniforms, target, viewProjection);
  setDrawn(gl, uniforms, target);
  gl.uniform3fv(uniforms.lookAlong, lookOf(viewProjection));
}
