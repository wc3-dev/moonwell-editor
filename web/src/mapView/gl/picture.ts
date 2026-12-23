/** The whole map from straight above, for the minimap: how it fits a square picture, letterboxed with north up. */
import { mat4 } from "gl-matrix";
import type { MapRect } from "../../bridge/index.ts";
import { canvasFormat } from "./canvas.ts";

/** Higher than any ground or model, and far enough for the water to be seen from straight above. */
const height = 30000;

/** Where the map goes in a square picture of `size` pixels, and the view that draws it there, north up. */
export type PictureView = {
  x: number;
  y: number;
  width: number;
  height: number;
  matrix: mat4;
  eye: [number, number, number];
};

/** A map with these edges, letterboxed in the middle to keep its shape. */
export function pictureView({ left, bottom, right, top }: MapRect, size: number): PictureView {
  const across = Math.max(right - left, 1);
  const up = Math.max(top - bottom, 1);
  const scale = size / Math.max(across, up);
  const width = Math.max(1, Math.round(across * scale));
  const tall = Math.max(1, Math.round(up * scale));
  const matrix = mat4.ortho(mat4.create(), -across / 2, across / 2, -up / 2, up / 2, 1, height * 2);
  const x = left + across / 2;
  const y = bottom + up / 2;
  // The camera looks down the z axis with north up: only a move.
  mat4.translate(matrix, matrix, [-x, -y, -height]);
  return {
    x: Math.floor((size - width) / 2),
    y: Math.floor((size - tall) / 2),
    width,
    height: tall,
    matrix,
    eye: [x, y, height * 100],
  };
}

/** The rows of a square picture of four bytes a pixel in the other order: WebGL reads the bottom row first. */
export function flipRows(pixels: Uint8Array, size: number): Uint8ClampedArray<ArrayBuffer> {
  const flipped = new Uint8ClampedArray(pixels.length);
  const row = size * 4;
  for (let line = 0; line < size; line++) {
    flipped.set(pixels.subarray(line * row, (line + 1) * row), (size - 1 - line) * row);
  }
  return flipped;
}

/** Where a point of the map is on a picture of `rect` that is `size` across, from its top left. */
export function onPicture(rect: MapRect, size: number, x: number, y: number): [number, number] {
  const [width, height] = [rect.right - rect.left, rect.top - rect.bottom];
  const scale = size / Math.max(width, height, 1);
  return [
    (x - rect.left) * scale + (size - width * scale) / 2,
    size - (y - rect.bottom) * scale - (size - height * scale) / 2,
  ];
}

/** The point of the map a pixel of such a picture shows, kept to the map. */
export function fromPicture(rect: MapRect, size: number, px: number, py: number): [number, number] {
  const [width, height] = [rect.right - rect.left, rect.top - rect.bottom];
  const scale = size / Math.max(width, height, 1);
  const x = rect.left + (px - (size - width * scale) / 2) / scale;
  const y = rect.bottom + (size - py - (size - height * scale) / 2) / scale;
  return [
    Math.min(Math.max(x, rect.left), rect.right),
    Math.min(Math.max(y, rect.bottom), rect.top),
  ];
}

/** A square picture the map is drawn into with several samples a pixel, and from there into one that can be read. */
export class PictureTarget {
  private readonly drawn: WebGLFramebuffer;
  private readonly plain: WebGLFramebuffer;
  private readonly buffers: WebGLRenderbuffer[];

  constructor(
    private readonly gl: WebGL2RenderingContext,
    private readonly size: number,
  ) {
    const samples = Math.min(4, gl.getParameter(gl.MAX_SAMPLES) as number);
    const buffer = (frame: WebGLFramebuffer, place: number, format: number, count: number) => {
      const made = gl.createRenderbuffer();
      gl.bindRenderbuffer(gl.RENDERBUFFER, made);
      gl.renderbufferStorageMultisample(gl.RENDERBUFFER, count, format, size, size);
      gl.bindFramebuffer(gl.FRAMEBUFFER, frame);
      gl.framebufferRenderbuffer(gl.FRAMEBUFFER, place, gl.RENDERBUFFER, made);
      return made;
    };
    this.drawn = gl.createFramebuffer();
    this.plain = gl.createFramebuffer();
    this.buffers = [
      buffer(this.drawn, gl.COLOR_ATTACHMENT0, canvasFormat(gl), samples),
      buffer(this.drawn, gl.DEPTH_ATTACHMENT, gl.DEPTH_COMPONENT24, samples),
      buffer(this.plain, gl.COLOR_ATTACHMENT0, canvasFormat(gl), 0),
    ];
  }

  /** Starts it, black all over. */
  begin(): void {
    const { gl } = this;
    this.goOn();
    gl.viewport(0, 0, this.size, this.size);
    gl.clearColor(0, 0, 0, 1);
    gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT);
  }

  /** Draws on in it. */
  goOn(): void {
    this.gl.bindFramebuffer(this.gl.FRAMEBUFFER, this.drawn);
  }

  /** Copies what is drawn into the plain one, and leaves that to be read. */
  resolve(): void {
    const { gl, size } = this;
    gl.bindFramebuffer(gl.READ_FRAMEBUFFER, this.drawn);
    gl.bindFramebuffer(gl.DRAW_FRAMEBUFFER, this.plain);
    gl.blitFramebuffer(0, 0, size, size, 0, 0, size, size, gl.COLOR_BUFFER_BIT, gl.NEAREST);
    this.read();
  }

  /** Reads from the plain one. */
  read(): void {
    this.gl.bindFramebuffer(this.gl.FRAMEBUFFER, this.plain);
  }

  /** The picture that was resolved last. Nothing can be drawn into it after. */
  taken(): ImageData {
    const { gl, size } = this;
    const pixels = new Uint8Array(size * size * 4);
    this.read();
    gl.readPixels(0, 0, size, size, gl.RGBA, gl.UNSIGNED_BYTE, pixels);
    gl.bindFramebuffer(gl.FRAMEBUFFER, null);
    for (const buffer of this.buffers) gl.deleteRenderbuffer(buffer);
    gl.deleteFramebuffer(this.drawn);
    gl.deleteFramebuffer(this.plain);
    // Water and models leave see-through alpha behind; the picture is solid.
    for (let at = 3; at < pixels.length; at += 4) pixels[at] = 255;
    return new ImageData(flipRows(pixels, size), size, size);
  }
}
