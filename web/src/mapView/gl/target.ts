/**
 * What the map is drawn into before it shows on the canvas: four samples a pixel, which in HD and Definitive Edition blend
 * light (canvas.ts) and have the way each solid surface faces beside its colour. What is drawn so far can be copied into
 * textures, how far away it is and those ways too, for what reads them: the water (behind.ts), the dark where surfaces meet
 * (occlusion.ts) and the fog (fogPass.ts). So nothing has to be drawn twice for them; WebGL2 does not hand out the canvas's own.
 */
import { blendsLight, canvasFormat, inLight, srgbGlsl } from "./canvas.ts";
import { fullScreen, program, type Shaders, shaders } from "./program.ts";
import { nearest } from "./sampling.ts";
import { bindTexture } from "./uniforms.ts";

/** The most samples a pixel has. */
const mostSamples = 4;

/** The copied colours as they are, for what holds the same. */
const asDrawn = `#version 300 es
precision highp float;
uniform sampler2D drawn;
out vec4 color;
void main() {
  color = vec4(texelFetch(drawn, ivec2(gl_FragCoord.xy), 0).rgb, 1.0);
}`;

/** The same for the canvas, which takes them as the screen has them. */
const toCanvas = `#version 300 es
precision highp float;
uniform sampler2D drawn;
out vec4 color;
${srgbGlsl}
void main() {
  vec3 rgb = texelFetch(drawn, ivec2(gl_FragCoord.xy), 0).rgb;
#ifdef LIGHT
  rgb = srgbOf(rgb);
#endif
  color = vec4(rgb, 1.0); // what blends leaves it see-through, and the page would show through
}`;

const sources = {
  showing: shaders(fullScreen, toCanvas),
  fading: shaders(fullScreen, asDrawn),
};

type Showing = {
  program: WebGLProgram;
  drawn: WebGLUniformLocation | null;
  /** No vertices: the shader makes its own. */
  nothing: WebGLVertexArrayObject;
};

function makeShowing(gl: WebGL2RenderingContext, sources: Shaders): Showing {
  const made = program(gl, sources);
  return {
    program: made,
    drawn: gl.getUniformLocation(made, "drawn"),
    nothing: gl.createVertexArray(),
  };
}

/** Ends once the card has done all it was given so far, or the context is lost: false when the wait has failed. */
async function drawnSoFar(gl: WebGL2RenderingContext): Promise<boolean> {
  const mark = gl.fenceSync(gl.SYNC_GPU_COMMANDS_COMPLETE, 0);
  if (!mark) return true;
  gl.flush();
  let state: number;
  do {
    await new Promise((resolve) => setTimeout(resolve, 5));
    state = gl.clientWaitSync(mark, 0, 0);
  } while (state === gl.TIMEOUT_EXPIRED);
  gl.deleteSync(mark);
  return state !== gl.WAIT_FAILED;
}

export class Target {
  /** The copies: its colours; how far away what it shows is; and the way that faces, each part from -1 to 1 as 0 to 1. */
  color: WebGLTexture | null = null;
  depth: WebGLTexture | null = null;
  facing: WebGLTexture | null = null;
  size: [number, number] = [0, 0];
  private readonly drawn: WebGLFramebuffer;
  /** What the copies are written through: the colours' own, and the other two's. */
  private readonly colorOnly: WebGLFramebuffer;
  private readonly shape: WebGLFramebuffer;
  private buffers: WebGLRenderbuffer[] = [];
  /** What shows it on the canvas, and what lays the copied colours over it; each made when it is first needed. */
  private showing: Showing | null = null;
  private fading: Showing | null = null;
  /** Whether the ways surfaces face are being written. */
  private facingOn = false;

  constructor(
    private readonly gl: WebGL2RenderingContext,
    /** Whether it has the ways surfaces face, and copies of its depth. */
    private readonly shaped: boolean,
  ) {
    this.drawn = gl.createFramebuffer();
    this.colorOnly = gl.createFramebuffer();
    this.shape = gl.createFramebuffer();
  }

  /** Starts a picture of `width` by `height` pixels, all of this sRGB colour. */
  begin(width: number, height: number, rgb: readonly [number, number, number]): void {
    const { gl } = this;
    this.fit(width, height);
    this.goOn();
    gl.viewport(0, 0, width, height);
    const [red = 0, green = 0, blue = 0] = blendsLight(gl) ? rgb.map(inLight) : rgb;
    this.faces(true);
    gl.clearBufferfv(gl.COLOR, 0, [red, green, blue, 1]);
    // Where nothing is drawn, toward whoever looks for a way there.
    if (this.shaped) gl.clearBufferfv(gl.COLOR, 1, [0.5, 0.5, 1, 1]);
    if (this.shaped) gl.clearBufferfi(gl.DEPTH_STENCIL, 0, 1, 0);
    else gl.clearBufferfv(gl.DEPTH, 0, [1]);
  }

  /** Has what is drawn next go into it, after something else was drawn into. */
  goOn(): void {
    this.gl.bindFramebuffer(this.gl.FRAMEBUFFER, this.drawn);
  }

  /** Whether what is drawn next gives the way it faces too, as what is solid does, or only colours. */
  readonly faces = (on: boolean): void => {
    const { gl } = this;
    if (!this.shaped || on === this.facingOn) return;
    this.facingOn = on;
    gl.drawBuffers([gl.COLOR_ATTACHMENT0, on ? gl.COLOR_ATTACHMENT1 : gl.NONE]);
  };

  /**
   * Whether what is drawn next is what the grid, the regions and the pathing are painted over later (overlayPass.ts), or hides
   * it; null once nothing more of either comes. Only for one that has the ways surfaces face.
   */
  paintable(is: boolean | null): void {
    const { gl } = this;
    if (is === null) {
      gl.disable(gl.STENCIL_TEST);
      return;
    }
    gl.enable(gl.STENCIL_TEST);
    gl.stencilFunc(gl.ALWAYS, is ? 1 : 0, 0xff);
    gl.stencilOp(gl.KEEP, gl.KEEP, gl.REPLACE);
  }

  /** Has what `draw` draws show only where the last thing seen is to be painted over. */
  onlyPaintable(draw: () => void): void {
    const { gl } = this;
    gl.enable(gl.STENCIL_TEST);
    gl.stencilFunc(gl.EQUAL, 1, 0xff);
    gl.stencilOp(gl.KEEP, gl.KEEP, gl.KEEP);
    draw();
    gl.disable(gl.STENCIL_TEST);
  }

  /** Copies the colours drawn so far. */
  copyColor(): void {
    this.copy(this.colorOnly, this.gl.COLOR_ATTACHMENT0, this.gl.COLOR_BUFFER_BIT);
  }

  /** Copies how far away what is drawn so far is, and the way it faces. */
  copyShape(): void {
    const { gl } = this;
    this.copy(this.shape, gl.COLOR_ATTACHMENT1, gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT);
  }

  /** Shows it on the canvas. */
  show(): void {
    const { gl } = this;
    this.copyColor();
    gl.bindFramebuffer(gl.FRAMEBUFFER, null);
    gl.viewport(0, 0, ...this.size);
    gl.disable(gl.BLEND);
    this.showing ??= makeShowing(gl, sources.showing);
    this.lay(this.showing);
  }

  /** Has what was drawn since `copyColor` be see-through, `strength` of it left: that copy goes over it for the rest. */
  fade(strength: number): void {
    const { gl } = this;
    this.faces(false);
    gl.enable(gl.BLEND);
    gl.blendColor(0, 0, 0, 1 - strength);
    gl.blendFunc(gl.CONSTANT_ALPHA, gl.ONE_MINUS_CONSTANT_ALPHA);
    this.fading ??= makeShowing(gl, sources.fading);
    this.lay(this.fading);
    gl.disable(gl.BLEND);
  }

  // Draws the copied colours over all of what is drawn into.
  private lay({ program, drawn, nothing }: Showing): void {
    const { gl } = this;
    gl.useProgram(program);
    bindTexture(gl, 0, this.color);
    gl.uniform1i(drawn, 0);
    gl.disable(gl.DEPTH_TEST);
    gl.bindVertexArray(nothing);
    gl.drawArrays(gl.TRIANGLES, 0, 3);
    gl.bindVertexArray(null);
    gl.enable(gl.DEPTH_TEST);
  }

  /**
   * Its colours as they are now, four bytes a pixel, the bottom row first. They come once the card has drawn them, which can be
   * a while when it has much to do; the page goes on meanwhile. Null when the context is lost before that.
   */
  async pixels(): Promise<Uint8Array | null> {
    const { gl } = this;
    const [width, height] = this.size;
    const pixels = new Uint8Array(width * height * 4);
    const buffer = gl.createBuffer();
    this.copyColor();
    gl.bindFramebuffer(gl.FRAMEBUFFER, this.colorOnly);
    gl.bindBuffer(gl.PIXEL_PACK_BUFFER, buffer);
    gl.bufferData(gl.PIXEL_PACK_BUFFER, pixels.length, gl.STREAM_READ);
    gl.readPixels(0, 0, width, height, gl.RGBA, gl.UNSIGNED_BYTE, 0);
    gl.bindBuffer(gl.PIXEL_PACK_BUFFER, null);
    gl.bindFramebuffer(gl.FRAMEBUFFER, null);
    const isDrawn = await drawnSoFar(gl);
    // What is read of a lost one is all black. The wait can fail a moment before the page is told that it is lost.
    if (!isDrawn || gl.isContextLost()) return null;
    gl.bindBuffer(gl.PIXEL_PACK_BUFFER, buffer);
    gl.getBufferSubData(gl.PIXEL_PACK_BUFFER, 0, pixels);
    gl.bindBuffer(gl.PIXEL_PACK_BUFFER, null);
    gl.deleteBuffer(buffer);
    return pixels;
  }

  // Copies what is drawn, one sample or their mean a pixel; it is drawn into again after.
  private copy(into: WebGLFramebuffer, from: number, what: number): void {
    const { gl } = this;
    const [width, height] = this.size;
    gl.bindFramebuffer(gl.READ_FRAMEBUFFER, this.drawn);
    gl.bindFramebuffer(gl.DRAW_FRAMEBUFFER, into);
    gl.readBuffer(from);
    gl.blitFramebuffer(0, 0, width, height, 0, 0, width, height, what, gl.NEAREST);
    this.goOn();
  }

  private fit(width: number, height: number): void {
    const { gl } = this;
    if (this.color && this.size[0] === width && this.size[1] === height) return;
    this.drop();
    this.size = [width, height];
    const samples = Math.min(mostSamples, gl.getParameter(gl.MAX_SAMPLES) as number);
    const drawnInto = (place: number, format: number) => {
      const buffer = gl.createRenderbuffer();
      gl.bindRenderbuffer(gl.RENDERBUFFER, buffer);
      gl.renderbufferStorageMultisample(gl.RENDERBUFFER, samples, format, width, height);
      gl.bindFramebuffer(gl.FRAMEBUFFER, this.drawn);
      gl.framebufferRenderbuffer(gl.FRAMEBUFFER, place, gl.RENDERBUFFER, buffer);
      this.buffers.push(buffer);
    };
    // Every pass binds this unit for itself.
    gl.activeTexture(gl.TEXTURE0);
    const copyOf = (copies: WebGLFramebuffer, place: number, format: number) => {
      const texture = gl.createTexture();
      gl.bindTexture(gl.TEXTURE_2D, texture);
      gl.texStorage2D(gl.TEXTURE_2D, 1, format, width, height);
      nearest(gl);
      gl.bindFramebuffer(gl.FRAMEBUFFER, copies);
      gl.framebufferTexture2D(gl.FRAMEBUFFER, place, gl.TEXTURE_2D, texture, 0);
      return texture;
    };
    const { COLOR_ATTACHMENT0: first, COLOR_ATTACHMENT1: second } = gl;
    // The depth has the marks of `paintable` beside it, and its copy must be like it. The card keeps room for them anyway.
    const [deep, depth] = this.shaped
      ? [gl.DEPTH_STENCIL_ATTACHMENT, gl.DEPTH24_STENCIL8]
      : [gl.DEPTH_ATTACHMENT, gl.DEPTH_COMPONENT24];
    drawnInto(first, canvasFormat(gl));
    drawnInto(deep, depth);
    this.color = copyOf(this.colorOnly, first, canvasFormat(gl));
    if (!this.shaped) return;
    drawnInto(second, gl.RGB10_A2);
    this.facing = copyOf(this.shape, first, gl.RGB10_A2);
    this.depth = copyOf(this.shape, deep, depth);
  }

  private drop(): void {
    for (const buffer of this.buffers) this.gl.deleteRenderbuffer(buffer);
    this.buffers = [];
    for (const copy of [this.color, this.depth, this.facing]) this.gl.deleteTexture(copy);
  }

  dispose(): void {
    const { gl } = this;
    this.drop();
    for (const frame of [this.drawn, this.colorOnly, this.shape]) gl.deleteFramebuffer(frame);
    for (const made of [this.showing, this.fading]) gl.deleteVertexArray(made?.nothing ?? null);
  }
}
