/**
 * Which models have how far away they are drawn ahead of them (`ModelLayer.shape`), and whether the card can go by it. The card then lights only what is nearest at each
 * place, and nothing that something else covers: with their light, the trees of a forest take far longer than where they are. That
 * is another round of all their triangles though, so it costs more than it saves where these are small or little covers another.
 * Either way the picture is the same.
 */
import type { MapGeoset } from "../model/model.ts";
import type { Drawn } from "./modelPass.ts";

/** What a copy of a model covers, seen from any side: about how many square units, and how many triangles it has for each of them. */
export type Cover = { surface: number; grain: number };

/** How many pixels high a unit is where the camera looks, and how many pixels the view has. */
export type ViewScale = { unit: number; pixels: number };

/**
 * From how many times as much as the view has room for it is worth it. On Lost Temple with its forests the card was done up to a third
 * sooner, from 7 times on; on a large map of small buildings it took a twentieth longer, with up to 6 times but for near the ground
 * (measured 2027-01-01).
 */
const crowded = 6.5;

/** How many triangles there are to a pixel at most. */
const finestTriangles = 1;

/** Of how many triangles of a geoset it is worked out how large they are: enough to tell of them all. */
const measured = 64;

/** What a model with these solid geosets covers that reaches so far from its place. */
export function coverOf(geosets: readonly Drawn[], reach: number): Cover {
  let [surface, triangles, far] = [0, 0, 0];
  for (const drawn of geosets) {
    const own = sizeOf(drawn.geoset);
    // Of a closed body half of the triangles face away, and the others are seen aslant.
    surface += own.area * (drawn.layers[0]?.layer.twoSided ? 0.5 : 0.25);
    triangles += drawn.geoset.indices.length / 3;
    far = Math.max(far, own.far);
  }
  // The bones can make a model larger than its file has it: a tree's do so many times over.
  if (far > 0) surface *= (reach / far) ** 2;
  return { surface, grain: surface > 0 ? triangles / surface : Number.POSITIVE_INFINITY };
}

// How large all triangles of a geoset are together, and how far from its place they reach, as its file has it.
function sizeOf({ positions, indices }: MapGeoset): { area: number; far: number } {
  const triangles = indices.length / 3;
  const step = Math.max(Math.floor(triangles / measured), 1);
  const part = (corner: number, axis: number) => positions[(indices[corner] ?? 0) * 3 + axis] ?? 0;
  let [area, far, count] = [0, 0, 0];
  for (let first = 0; first + 2 < indices.length; first += step * 3) {
    const [x, y, z] = [part(first, 0), part(first, 1), part(first, 2)];
    const [ux, uy, uz] = [part(first + 1, 0) - x, part(first + 1, 1) - y, part(first + 1, 2) - z];
    const [vx, vy, vz] = [part(first + 2, 0) - x, part(first + 2, 1) - y, part(first + 2, 2) - z];
    area += Math.hypot(uy * vz - uz * vy, uz * vx - ux * vz, ux * vy - uy * vx) / 2;
    far = Math.max(far, Math.hypot(x, y, z));
    count++;
  }
  return { area: count > 0 ? (area / count) * triangles : 0, far };
}

/** How fine the finest models are that are worth it in a view that sees so many copies of each; 0 where none are. */
export function finestAhead(
  seen: readonly { loaded: { cover: Cover }; room: { count: number } }[],
  { unit, pixels }: ViewScale,
): number {
  const finest = finestTriangles * unit * unit;
  let covered = 0;
  for (const { loaded, room } of seen) {
    const { surface, grain } = loaded.cover;
    if (grain <= finest) covered += surface * room.count;
  }
  return covered * unit * unit >= crowded * pixels ? finest : 0;
}

/**
 * Whether the card has a model's corners at the very same places in the shader that draws how far it is and in the one that lights it. No
 * card has to, and one that did not would leave holes in the models. So it is tried once: what the second draws of what the first has
 * drawn must be nowhere nearer.
 */
export class DepthTrial {
  private query: WebGLQuery | null = null;
  private same: boolean | null = null;

  constructor(private readonly gl: WebGL2RenderingContext) {}

  /** What has come of it: whether they are the same, or that it is still to be tried, or that the card has not told yet. */
  get result(): "same" | "other" | "untried" | "open" {
    const { gl, query } = this;
    if (query && gl.getQueryParameter(query, gl.QUERY_RESULT_AVAILABLE)) {
      this.same = !gl.getQueryParameter(query, gl.QUERY_RESULT);
      this.dispose();
    }
    if (this.same === null) return this.query ? "open" : "untried";
    return this.same ? "same" : "other";
  }

  /** Tries it by what `draw` draws: what is nearer than what the other shader has drawn. */
  by(draw: () => void): void {
    const { gl } = this;
    this.query = gl.createQuery();
    gl.beginQuery(gl.ANY_SAMPLES_PASSED, this.query);
    draw();
    gl.endQuery(gl.ANY_SAMPLES_PASSED);
  }

  dispose(): void {
    this.gl.deleteQuery(this.query);
    this.query = null;
  }
}
