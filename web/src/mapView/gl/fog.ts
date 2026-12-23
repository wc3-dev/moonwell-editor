/**
 * World Editor's terrain fog as the game's shaders have it (read in 3.0.1, and measured against it in every style): how
 * much of it lies over a surface goes by how far along the camera's look the surface is, squared. What blends has it in
 * its own shader, as everything has in Classic, where it mixes with the colours as the screen has them; over what is
 * solid HD and Definitive Edition lay it in a pass of its own (fogPass.ts), in linear light.
 */
import type { MapFog } from "../../bridge/index.ts";
import { rgb } from "./color.ts";

/** The fog of one frame: the map's, and where the camera's eye is. */
export type FogAt = MapFog & { eye: ArrayLike<number> };

/** The style that thickens downwards. */
const byHeight = 3;

/** A map's fog as its mode draws it: Classic has no limit, and of the one by height only the linear fog with it. */
export function fogAt(fog: MapFog, pbr: boolean, eye: ArrayLike<number>): FogAt {
  if (pbr) return { ...fog, eye };
  const linear = { style: 0, start: fog.linearStart, end: fog.linearEnd };
  return { ...fog, ...(fog.style === byHeight && linear), most: 1, eye };
}

/** The fog on what blends, which goes by the limit only where the fog is by height. */
export function onBlended(fog: FogAt | null): FogAt | null {
  return fog && fog.style !== byHeight ? { ...fog, most: 1 } : fog;
}

export const fogUniforms = [
  "fogStyle",
  "fogRange",
  "fogHeights",
  "fogDensity",
  "fogMost",
  "fogColor",
  "fogEye",
];

/**
 * `float fogOver(float far, vec3 world)`: how much of the fog's colour lies over a point `far` along the camera's look;
 * `float fogHere(vec3 world)`: the same for the fragment being drawn, which is at `world`.
 */
export const fogGlsl = `
uniform int fogStyle;
uniform vec4 fogRange; // where it begins and is thickest, and the linear one that the fog by height has with it
uniform vec2 fogHeights;
uniform float fogDensity;
uniform float fogMost;
uniform vec3 fogColor;
uniform vec3 fogEye;
float between(float at, float from, float to) {
  return clamp((at - from) / max(to - from, 0.001), 0.0, 1.0);
}
float fogOver(float far, vec3 world) {
  if (fogStyle < 0) return 0.0;
  if (fogStyle == ${byHeight}) {
    float flatly = distance(world.xy, fogEye.xy);
    float low = between(-min(world.z, fogEye.z), -fogHeights.x, -fogHeights.y);
    float over = max(between(flatly, fogRange.x, fogRange.y) * low,
      between(flatly, fogRange.z, fogRange.w) * clamp(fogMost, 0.0, 1.0));
    return over * over;
  }
  float past = between(far, fogRange.x, fogRange.y);
  if (fogStyle > 0) {
    float thick = max(fogDensity * (fogStyle > ${byHeight} ? past : far), 0.0);
    past = 1.0 - exp(-(fogStyle == 2 || fogStyle == 5 ? thick * thick : thick));
  }
  return past * past * min(fogMost * fogMost, 1.0);
}
float fogHere(vec3 world) {
  return fogOver(1.0 / gl_FragCoord.w, world);
}`;

/** Sets `fogGlsl`'s uniforms on the program in use; null for no fog. */
export function setFogUniforms(
  gl: WebGL2RenderingContext,
  uniforms: Record<string, WebGLUniformLocation | null>,
  fog: FogAt | null,
): void {
  gl.uniform1i(uniforms.fogStyle ?? null, fog ? fog.style : -1);
  if (!fog) return;
  gl.uniform4f(uniforms.fogRange ?? null, fog.start, fog.end, fog.linearStart, fog.linearEnd);
  gl.uniform2f(uniforms.fogHeights ?? null, fog.heightStart, fog.heightEnd);
  gl.uniform1f(uniforms.fogDensity ?? null, fog.density);
  gl.uniform1f(uniforms.fogMost ?? null, fog.most);
  gl.uniform3fv(uniforms.fogColor ?? null, rgb(fog.color));
  gl.uniform3f(uniforms.fogEye ?? null, fog.eye[0] ?? 0, fog.eye[1] ?? 0, fog.eye[2] ?? 0);
}
