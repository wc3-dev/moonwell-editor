/**
 * How the canvas blends. Classic blends the colours as the screen has them; HD and Definitive Edition blend light, so
 * one ground texture fading into the next, the foam and see-through models mix as light does (seen in 3.0.1). The canvas
 * then holds sRGB and the card turns the shaders' linear colours to it, after blending. Where the browser cannot do that
 * (drawingBufferStorage), HD blends as Classic does.
 */

/** The context with what TypeScript's DOM types lack yet. */
type Storing = {
  drawingBufferStorage?: (format: number, width: number, height: number) => void;
  drawingBufferFormat?: number;
};

/** The contexts whose canvas blends in linear light. */
const linear = new WeakSet<WebGL2RenderingContext>();

/** Asks for the canvas to blend in linear light or as Classic does; for before anything is made on the context. */
export function setBlending(gl: WebGL2RenderingContext, inLight: boolean): void {
  linear.delete(gl);
  const canvas = gl as WebGL2RenderingContext & Storing;
  if (typeof canvas.drawingBufferStorage !== "function") return;
  const format = inLight ? gl.SRGB8_ALPHA8 : gl.RGBA8;
  canvas.drawingBufferStorage(format, gl.drawingBufferWidth, gl.drawingBufferHeight);
  if (inLight && canvas.drawingBufferFormat === gl.SRGB8_ALPHA8) linear.add(gl);
}

/** Whether the canvas blends in linear light. */
export function blendsLight(gl: WebGL2RenderingContext): boolean {
  return linear.has(gl);
}

/** The format of a picture drawn like the canvas, or copied from it. */
export function canvasFormat(gl: WebGL2RenderingContext): number {
  return blendsLight(gl) ? gl.SRGB8_ALPHA8 : gl.RGBA8;
}

/** A shader's source for this context: with LIGHT defined where the canvas blends in linear light. */
export function forCanvas(gl: WebGL2RenderingContext, source: string): string {
  return blendsLight(gl) ? source.replace(/^(#version .*\n)/, "$1#define LIGHT\n") : source;
}

/** Clears the canvas to an sRGB colour. */
export function clearCanvas(gl: WebGL2RenderingContext, red: number, green: number, blue: number) {
  const part = (c: number) =>
    !blendsLight(gl) ? c : c <= 0.04045 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4;
  gl.clearColor(part(red), part(green), part(blue), 1);
  gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT);
}

/** Makes the canvas solid: surfaces blended over others leave it see-through, and the page would show through. */
export function makeSolid(gl: WebGL2RenderingContext): void {
  gl.colorMask(false, false, false, true);
  gl.clearColor(0, 0, 0, 1);
  gl.clear(gl.COLOR_BUFFER_BIT);
  gl.colorMask(true, true, true, true);
}

/** `vec3 onCanvas(vec3 rgb)`: an sRGB colour as the canvas takes it, linear where it blends in linear light. */
export const canvasGlsl = `
vec3 onCanvas(vec3 rgb) {
#ifdef LIGHT
  return mix(rgb / 12.92, pow((rgb + 0.055) / 1.055, vec3(2.4)), step(0.04045, rgb));
#else
  return rgb;
#endif
}`;
