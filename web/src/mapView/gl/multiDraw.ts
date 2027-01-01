/**
 * Many draws in one call, for what a program draws by nothing but the draw's number. The browser checks a call once and hands it on once,
 * which takes longer than the card needs for a small model (measured 2027-01-01).
 */
import type { UniformsIn } from "./uniforms.ts";

/** An extension TypeScript's DOM types lack. */
type MultiDraw = {
  multiDrawElementsInstancedWEBGL(
    mode: number,
    counts: Int32Array,
    countsFrom: number,
    type: number,
    starts: Int32Array,
    startsFrom: number,
    copies: Int32Array,
    copiesFrom: number,
    draws: number,
  ): void;
};

/** Has a context draw many at once, where the browser can; for before it makes a program of `multiDrawGlsl`. */
export function takeMultiDraw(gl: WebGL2RenderingContext): MultiDraw | null {
  return gl.getExtension("WEBGL_multi_draw") as MultiDraw | null;
}

/** `int drawn`: the number of the draw among those of its call; for the top of a vertex shader, before all else. */
export const multiDrawGlsl = `
#ifdef GL_ANGLE_multi_draw
#extension GL_ANGLE_multi_draw : require
#define drawn gl_DrawID
#else
uniform int drawn;
#endif`;
export const multiDrawUniforms = ["drawn"] as const;

/** Draws to come: how many corners each has, the byte its first is at, and how many copies. */
export class Draws {
  private readonly lists: [counts: Int32Array, starts: Int32Array, copies: Int32Array];
  count = 0;

  /** @param most How many there is room for. */
  constructor(private readonly most: number) {
    this.lists = [new Int32Array(most), new Int32Array(most), new Int32Array(most)];
  }

  get isFull(): boolean {
    return this.count === this.most;
  }

  add(corners: number, start: number, copies: number): void {
    const [counts, starts, many] = this.lists;
    counts[this.count] = corners;
    starts[this.count] = start;
    many[this.count] = copies;
    this.count++;
  }

  /** Draws them with the program in use, in order, and has none to come. */
  draw(
    gl: WebGL2RenderingContext,
    multiDraw: MultiDraw | null,
    uniforms: UniformsIn<typeof multiDrawUniforms>,
  ): void {
    const { count, lists } = this;
    const [counts, starts, many] = lists;
    const [mode, type] = [gl.TRIANGLES, gl.UNSIGNED_INT];
    this.count = 0;
    if (multiDraw) {
      multiDraw.multiDrawElementsInstancedWEBGL(mode, counts, 0, type, starts, 0, many, 0, count);
      return;
    }
    for (let draw = 0; draw < count; draw++) {
      gl.uniform1i(uniforms.drawn, draw);
      gl.drawElementsInstanced(mode, counts[draw] ?? 0, type, starts[draw] ?? 0, many[draw] ?? 0);
    }
  }
}
