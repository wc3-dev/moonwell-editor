/** How the texture that is bound is read between its texels. Past its edges it goes on as it is there. */

/** Has the nearest texel read. */
export function nearest(gl: WebGL2RenderingContext): void {
  sampled(gl, gl.NEAREST);
}

/** Has the texels around a point blended. */
export function smooth(gl: WebGL2RenderingContext): void {
  sampled(gl, gl.LINEAR);
}

function sampled(gl: WebGL2RenderingContext, filter: number): void {
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, filter);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, filter);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE);
}
