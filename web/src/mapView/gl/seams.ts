/**
 * Which cliffs an edit has lit another way, and the normals that light a cliff without a seam (cliffNormals.ts) on the card. A
 * map has tens of thousands of cliffs, and a stroke of the brush is to wait only for those near it.
 */
import type { CliffPiece, CornerArea } from "../../bridge/index.ts";
import { normalsAcross } from "./modelShader.ts";
import { floatRows, floatTexture } from "./program.ts";

/** All that two areas reach over. */
export function around(one: CornerArea | null, other: CornerArea | null): CornerArea | null {
  if (!one || !other) return one ?? other;
  return {
    left: Math.min(one.left, other.left),
    bottom: Math.min(one.bottom, other.bottom),
    right: Math.max(one.right, other.right),
    top: Math.max(one.top, other.top),
  };
}

/** The corners some pieces stand on, and all between them; null for none. */
export function cornersOf(pieces: Iterable<CliffPiece | null>): CornerArea | null {
  let area: CornerArea | null = null;
  for (const piece of pieces) {
    if (!piece) continue;
    const { column, row, across, up } = piece;
    area = around(area, { left: column, bottom: row, right: column + across, top: row + up });
  }
  return area;
}

/** The corners of the pieces that differ between a batch's before an edit and after it; null where none does. */
export function changedCorners(
  before: readonly (CliffPiece | null)[],
  now: readonly (CliffPiece | null)[],
): CornerArea | null {
  const others = (one: typeof before, other: typeof before) =>
    cornersOf(one.filter((piece, copy) => piece !== other[copy]));
  return around(others(before, now), others(now, before));
}

/** Whether a piece stands on a corner of an area, or no more than `reach` corners beside it. */
function isNear({ column, row, across, up }: CliffPiece, area: CornerArea, reach: number): boolean {
  return (
    column <= area.right + reach &&
    column + across >= area.left - reach &&
    row <= area.top + reach &&
    row + up >= area.bottom - reach
  );
}

/** The most tiles a piece lies over, one way. */
const longest = 2;

/**
 * Which of a batch's copies are to be lit anew when the ground or the cliffs of an area are others now, by their numbers: those
 * that stand on it or beside it. `beside` are those that stand on a corner with one of these, which its light goes by too.
 */
export function copiesNear(
  pieces: readonly (CliffPiece | null)[],
  area: CornerArea,
): { own: number[]; beside: number[] } {
  const own: number[] = [];
  const beside: number[] = [];
  pieces.forEach((piece, copy) => {
    if (!piece || !isNear(piece, area, 1 + longest)) return;
    (isNear(piece, area, 1) ? own : beside).push(copy);
  });
  return { own, beside };
}

/** The normals of a cliff's geoset on the card: those of each copy, one after another. */
export class SeamlessNormals {
  texture: WebGLTexture | null = null;
  readonly #gl: WebGL2RenderingContext;
  /** How many numbers a copy has. */
  readonly #size: number;
  /** What the texture has. */
  #normals = new Float32Array(0);

  /** @param size How many numbers a copy has: three a vertex. */
  constructor(gl: WebGL2RenderingContext, size: number) {
    this.#gl = gl;
    this.#size = size;
  }

  /**
   * Takes the normals of some of the copies, one after another in `normals`.
   * @param count How many copies there are in all.
   */
  take(count: number, copies: readonly number[], normals: Float32Array): void {
    const [size, across] = [this.#size, normalsAcross * 3];
    const grows = count * size > this.#normals.length;
    if (grows) {
      const before = this.#normals;
      // Room for some more, so that not every edit makes it anew.
      const rows = Math.ceil((count * size * (before.length > 0 ? 1.25 : 1)) / across);
      this.#normals = new Float32Array(rows * across);
      this.#normals.set(before);
    }
    const written = new Set<number>();
    copies.forEach((copy, nth) => {
      const start = copy * size;
      this.#normals.set(normals.subarray(nth * size, (nth + 1) * size), start);
      const last = Math.floor((start + size - 1) / across);
      for (let row = Math.floor(start / across); row <= last; row++) written.add(row);
    });
    if (grows || !this.texture) {
      this.dispose();
      const rows = Math.max(this.#normals.length / across, 1);
      this.texture = floatTexture(this.#gl, normalsAcross, rows, this.#normals, 3);
      return;
    }
    for (const rows of runsOf(written)) {
      floatRows(this.#gl, this.texture, normalsAcross, rows, this.#normals, 3);
    }
  }

  dispose(): void {
    this.#gl.deleteTexture(this.texture);
  }
}

/** Numbers as runs of those that follow one another, both ends in them. */
export function runsOf(numbers: Iterable<number>): { from: number; to: number }[] {
  const runs: { from: number; to: number }[] = [];
  for (const number of [...numbers].sort((a, b) => a - b)) {
    const last = runs.at(-1);
    if (last && last.to === number - 1) last.to = number;
    else runs.push({ from: number, to: number });
  }
  return runs;
}
