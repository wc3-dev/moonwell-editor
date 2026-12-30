/** The hidden picture the placed things are drawn into to find the one under the mouse: a colour a pixel, and the depth. */
import { colorToNumber } from "../picking.ts";

export class PickPass {
  private readonly frame: WebGLFramebuffer;
  private readonly color: WebGLRenderbuffer;
  private readonly depth: WebGLRenderbuffer;
  private size: [number, number] = [0, 0];

  constructor(private readonly gl: WebGL2RenderingContext) {
    this.frame = gl.createFramebuffer();
    this.color = gl.createRenderbuffer();
    this.depth = gl.createRenderbuffer();
  }

  /** Starts an empty picture as large as the canvas. */
  begin(width: number, height: number): void {
    const { gl } = this;
    gl.bindFramebuffer(gl.FRAMEBUFFER, this.frame);
    if (this.size[0] !== width || this.size[1] !== height) {
      this.size = [width, height];
      for (const [buffer, format, place] of [
        [this.color, gl.RGBA8, gl.COLOR_ATTACHMENT0],
        [this.depth, gl.DEPTH_COMPONENT24, gl.DEPTH_ATTACHMENT],
      ] as const) {
        gl.bindRenderbuffer(gl.RENDERBUFFER, buffer);
        gl.renderbufferStorage(gl.RENDERBUFFER, format, width, height);
        gl.framebufferRenderbuffer(gl.FRAMEBUFFER, place, gl.RENDERBUFFER, buffer);
      }
    }
    gl.viewport(0, 0, width, height);
    gl.clearColor(0, 0, 0, 0);
    gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT);
  }

  /** The number drawn at a pixel from the canvas's top left, 0 for none; the canvas is drawn on again after. */
  numberAt(px: number, py: number): number {
    const { gl } = this;
    const [r = 0, g = 0, b = 0, a = 0] = this.read(
      Math.floor(px),
      this.size[1] - 1 - Math.floor(py),
    );
    gl.bindFramebuffer(gl.FRAMEBUFFER, null);
    return colorToNumber(r, g, b, a);
  }

  private read(x: number, y: number): Uint8Array {
    const { gl } = this;
    const pixel = new Uint8Array(4);
    gl.readPixels(x, y, 1, 1, gl.RGBA, gl.UNSIGNED_BYTE, pixel);
    return pixel;
  }

  dispose(): void {
    this.gl.deleteFramebuffer(this.frame);
    this.gl.deleteRenderbuffer(this.color);
    this.gl.deleteRenderbuffer(this.depth);
  }
}
