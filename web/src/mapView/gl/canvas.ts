/**
 * How what is drawn of the map blends. Classic blends the colours as the screen has them; HD and Definitive Edition blend
 * light, so one ground texture fading into the next, the foam and see-through models mix as light does (seen in 3.0.1). What
 * the map is drawn into (target.ts) then holds sRGB, and the card turns the shaders' linear colours to it, after blending.
 */

/** The contexts that blend in linear light. */
const linear = new WeakSet<WebGL2RenderingContext>();

/** Has a context blend in linear light or as Classic does; for before anything is made on it. */
export function setBlending(gl: WebGL2RenderingContext, light: boolean): void {
  if (light) linear.add(gl);
  else linear.delete(gl);
}

/** Whether a context blends in linear light. */
export function blendsLight(gl: WebGL2RenderingContext): boolean {
  return linear.has(gl);
}

/** The format of what the map is drawn into, and of copies of it. */
export function canvasFormat(gl: WebGL2RenderingContext): number {
  return blendsLight(gl) ? gl.SRGB8_ALPHA8 : gl.RGBA8;
}

/** A shader's source for a context that blends in linear light or not: with LIGHT defined where it does. */
export function forCanvas(source: string, light: boolean): string {
  return light ? source.replace(/^(#version .*\n)/, "$1#define LIGHT\n") : source;
}

/** A part of an sRGB colour in linear light. */
export const inLight = (part: number): number =>
  part <= 0.04045 ? part / 12.92 : ((part + 0.055) / 1.055) ** 2.4;

/** `vec3 onCanvas(vec3 rgb)`: an sRGB colour as what the map is drawn into takes it, linear where it blends in linear light. */
export const canvasGlsl = `
vec3 onCanvas(vec3 rgb) {
#ifdef LIGHT
  return mix(rgb / 12.92, pow((rgb + 0.055) / 1.055, vec3(2.4)), step(0.04045, rgb));
#else
  return rgb;
#endif
}`;

/** `vec3 srgbOf(vec3 c)`: a linear colour as sRGB. */
export const srgbGlsl = `
vec3 srgbOf(vec3 c) {
  c = clamp(c, 0.0, 1.0);
  return mix(c * 12.92, 1.055 * pow(c, vec3(1.0 / 2.4)) - 0.055, step(0.0031308, c));
}`;
