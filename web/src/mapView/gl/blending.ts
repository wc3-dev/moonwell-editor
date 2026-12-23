/** How the layers of models and their particles go over what is drawn already, and what the fog does to them. */
import { blends } from "../model/layers.ts";

/** Whether something covers what is behind it, where it is drawn at all. */
export const covers = (blend: number): boolean => blend === blends.none || blend === blends.key;

/** Has what is drawn next go over what is there in one of `blends`. */
export function blendAs(gl: WebGL2RenderingContext, blend: number): void {
  if (covers(blend)) {
    gl.disable(gl.BLEND);
    return;
  }
  gl.enable(gl.BLEND);
  if (blend === blends.add || blend === blends.addAlpha) gl.blendFunc(gl.SRC_ALPHA, gl.ONE);
  else if (blend === blends.modulate) gl.blendFunc(gl.ZERO, gl.SRC_COLOR);
  else if (blend === blends.modulate2x) gl.blendFunc(gl.DST_COLOR, gl.SRC_COLOR);
  else gl.blendFunc(gl.SRC_ALPHA, gl.ONE_MINUS_SRC_ALPHA);
}

/**
 * `vec3 glaring(int blend, vec3 rgb, float alpha)`: a linear colour of a Classic layer among those of Reforged and Definitive
 * Edition, where one that adds its light gives more of it, the less see-through it is (read in 3.0.1, and measured against it);
 * for a shader with `srgbOf` (lighting.ts).
 */
export const glaringGlsl = `
vec3 glaring(int blend, vec3 rgb, float alpha) {
  return blend == ${blends.add} || blend == ${blends.addAlpha} ? mix(rgb, srgbOf(rgb), alpha) : rgb;
}`;

/**
 * `vec3 blendFogged(int blend, vec3 rgb, vec3 fogged, float fog)`: a colour in the fog by how it blends: what is added fades
 * to nothing, what multiplies to no change; for a shader with nothing else.
 */
export const blendFogGlsl = `
vec3 blendFogged(int blend, vec3 rgb, vec3 fogged, float fog) {
  if (blend == ${blends.add} || blend == ${blends.addAlpha}) fogged = vec3(0.0);
  if (blend == ${blends.modulate}) fogged = vec3(1.0);
  if (blend == ${blends.modulate2x}) fogged = vec3(0.5);
  return mix(rgb, fogged, fog);
}`;
