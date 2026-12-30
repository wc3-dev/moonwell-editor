/** How the layers of models and their particles go over what is drawn already, how much shows of them, and what the fog does to them. */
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
 * `float shown(int blend, float least, float most)`: how much a colour changes what it goes over, by the least and the most of
 * its red, green and blue: black does nothing where it is added, nor white where it multiplies. `float leastOf(vec3 rgb)` is
 * that least; lighting.ts has the most.
 */
export const shownGlsl = `
float leastOf(vec3 rgb) {
  return min(min(rgb.r, rgb.g), rgb.b);
}
float shown(int blend, float least, float most) {
  if (blend == ${blends.add} || blend == ${blends.addAlpha}) return most;
  if (blend == ${blends.modulate}) return 1.0 - least;
  if (blend == ${blends.modulate2x}) return 2.0 * max(abs(least - 0.5), abs(most - 0.5));
  return 1.0;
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
