/**
 * A canvas's WebGL2 context and what is made on it. The graphics card can take the context away (a driver reset, the GPU
 * process ending). The browser gives it back once asked for it, and then everything is made again, so the canvas does not
 * stay blank.
 */
import { forgetPrograms } from "./program.ts";

/** An extension TypeScript's DOM types lack. */
type ProvokingVertex = {
  readonly FIRST_VERTEX_CONVENTION_WEBGL: number;
  provokingVertexWEBGL(which: number): void;
};

/**
 * Has what is the same all over a triangle (a `flat` value between the shaders) come from its first corner, not its last. The
 * views give all corners the same, but Direct3D takes the first, and to give the last one the browser puts a shader of its own
 * between the two, with which a map's models took twice as long (measured 2026-12-23).
 */
function takeFirstCorner(gl: WebGL2RenderingContext): void {
  const extension = gl.getExtension("WEBGL_provoking_vertex") as ProvokingVertex | null;
  extension?.provokingVertexWEBGL(extension.FIRST_VERTEX_CONVENTION_WEBGL);
}

/** Makes everything on a context; returns what drops it again. */
export type Build = (gl: WebGL2RenderingContext) => () => void;

export class GlHost {
  /** Null where the browser has no WebGL2. */
  readonly gl: WebGL2RenderingContext | null;
  private drop: (() => void) | null = null;

  constructor(
    private readonly canvas: HTMLCanvasElement,
    private readonly build: Build,
  ) {
    // One sample a pixel: what is drawn has more, and shows on it when it is done (target.ts).
    this.gl = canvas.getContext("webgl2", { alpha: true, antialias: false, depth: false });
    canvas.addEventListener("webglcontextlost", (event) => {
      // Without this the browser does not give the context back.
      event.preventDefault();
      // The browser draws a white page with a sad face in place of a lost one. Hidden any other way it would lose the keyboard.
      canvas.style.opacity = "0";
      this.clear();
      if (this.gl) forgetPrograms(this.gl);
    });
    canvas.addEventListener("webglcontextrestored", () => {
      canvas.style.opacity = "";
      this.make();
    });
  }

  /** Makes everything anew, in place of what was made before. A lost context waits until it is back. */
  make(): void {
    this.clear();
    if (!this.gl || this.gl.isContextLost()) return;
    takeFirstCorner(this.gl);
    this.drop = this.build(this.gl);
  }

  /** Whether the graphics card has taken the context away and it is not back yet. */
  get isLost(): boolean {
    return this.gl?.isContextLost() ?? false;
  }

  /** Ends once a lost context is back and all is made anew; at once for one that is there. */
  async back(): Promise<void> {
    if (!this.isLost) return;
    await new Promise((resolve) =>
      this.canvas.addEventListener("webglcontextrestored", resolve, { once: true }),
    );
  }

  /** Drops what was made. */
  clear(): void {
    this.drop?.();
    this.drop = null;
  }
}
