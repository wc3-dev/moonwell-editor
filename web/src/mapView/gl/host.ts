/**
 * A canvas's WebGL2 context and what is made on it. The graphics card can take the context away (a driver reset, the GPU
 * process ending). The browser gives it back once asked for it, and then everything is made again, so the canvas does not
 * stay blank.
 */

/** Makes everything on a context; returns what drops it again. */
export type Build = (gl: WebGL2RenderingContext) => () => void;

export class GlHost {
  /** Null where the browser has no WebGL2. */
  readonly gl: WebGL2RenderingContext | null;
  private drop: (() => void) | null = null;

  constructor(
    canvas: HTMLCanvasElement,
    private readonly build: Build,
  ) {
    // With alpha, which a canvas that blends in linear light needs (canvas.ts); what draws on it leaves it solid.
    this.gl = canvas.getContext("webgl2", { alpha: true, antialias: true });
    canvas.addEventListener("webglcontextlost", (event) => {
      // Without this the browser does not give the context back.
      event.preventDefault();
      this.clear();
    });
    canvas.addEventListener("webglcontextrestored", () => this.make());
  }

  /** Makes everything anew, in place of what was made before. A lost context waits until it is back. */
  make(): void {
    this.clear();
    if (this.gl && !this.gl.isContextLost()) this.drop = this.build(this.gl);
  }

  /** Drops what was made. */
  clear(): void {
    this.drop?.();
    this.drop = null;
  }
}
