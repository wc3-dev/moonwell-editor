/**
 * The terrain's numbers on the card, a texture each, which everything that lies on the ground or stands on it is drawn by. An
 * edit writes only the rows it changed.
 */
import { type Patch, slopes, type Terrain, wholeOf, widened } from "../terrain.ts";
import { reliefReach } from "./culling.ts";
import { type Dark, darkCells } from "./dark.ts";
import { floatRows, floatTexture, maskTexture } from "./program.ts";
import { surfaceOf } from "./water.ts";

/** What it has a texture of, and how many numbers a corner has there. */
const channels = { heights: 1, relief: 1, slopes: 2, surface: 2 } as const;
type Sheet = keyof typeof channels;
type On<Card> = Record<Sheet, Card>;

export class Land {
  /**
   * The ground's heights; those without cliff levels, which cliffs stand on; how the ground falls (`slopes`); and the water's
   * surface with its light (`surfaceOf`).
   */
  textures: On<WebGLTexture>;
  /** The baked Classic shadows, and the dark outside the playable area. */
  dark: Dark;
  /** The greatest height without cliff levels, either way. */
  reach = 0;
  /** The least height of the ground: at least as low as it is anywhere. */
  lowest = 0;
  private numbers: On<Float32Array>;

  /** @param blocks Whether the dark lies in blocks, as Classic's does (dark.ts). */
  constructor(
    private readonly gl: WebGL2RenderingContext,
    public terrain: Terrain,
    private readonly blocks: boolean,
  ) {
    this.numbers = numbersOf(terrain);
    this.textures = this.sheets();
    this.dark = this.darkness();
    this.reach = reliefReach(terrain.relief);
    this.lowest = least(terrain.ground);
  }

  /** How the ground falls at each corner, two numbers each. */
  get falls(): Float32Array {
    return this.numbers.slopes;
  }

  /** Takes another terrain in place of the one it has. */
  replace(terrain: Terrain): void {
    this.drop();
    this.terrain = terrain;
    this.numbers = numbersOf(terrain);
    this.textures = this.sheets();
    this.dark = this.darkness();
    this.reach = reliefReach(terrain.relief);
    this.lowest = least(terrain.ground);
  }

  /** Takes over what a patch has written into its terrain. */
  patch({ area, dark }: Patch): void {
    const { gl, terrain, numbers, textures } = this;
    // A corner falls by those beside it.
    const wide = widened(area, terrain);
    slopes(terrain, wide, numbers.slopes);
    surfaceOf(terrain, wide, numbers.surface);
    for (const sheet of Object.keys(channels) as Sheet[]) {
      const rows = { from: wide.bottom, to: wide.top };
      floatRows(gl, textures[sheet], terrain.columns, rows, numbers[sheet], channels[sheet]);
    }
    const changed = (heights: Float32Array) => rowsOf(heights, terrain, area.bottom, area.top);
    this.reach = Math.max(this.reach, reliefReach(changed(terrain.relief)));
    this.lowest = Math.min(this.lowest, least(changed(terrain.ground)));
    if (!dark) return;
    gl.deleteTexture(this.dark.texture);
    this.dark = this.darkness();
  }

  private sheets(): On<WebGLTexture> {
    const { columns, rows } = this.terrain;
    const made = (Object.keys(channels) as Sheet[]).map((sheet) => [
      sheet,
      floatTexture(this.gl, columns, rows, this.numbers[sheet], channels[sheet]),
    ]);
    return Object.fromEntries(made);
  }

  private darkness(): Dark {
    const { gl, terrain, blocks } = this;
    const { cells, across, down } = darkCells(terrain, blocks);
    return {
      texture: maskTexture(gl, across, down, cells),
      origin: [terrain.left, terrain.bottom],
      cells: [across, down],
      shadows: true,
      outside: true,
      faint: false,
    };
  }

  private drop(): void {
    for (const texture of Object.values(this.textures)) this.gl.deleteTexture(texture);
    this.gl.deleteTexture(this.dark.texture);
  }

  dispose(): void {
    this.drop();
  }
}

/** What a terrain has for each texture; the first two are its own lists. */
function numbersOf(terrain: Terrain): On<Float32Array> {
  return {
    heights: terrain.ground,
    relief: terrain.relief,
    slopes: slopes(terrain),
    surface: surfaceOf(terrain, wholeOf(terrain)),
  };
}

const rowsOf = (
  heights: Float32Array,
  { columns }: Terrain,
  from: number,
  to: number,
): Float32Array => heights.subarray(from * columns, (to + 1) * columns);

const least = (heights: Float32Array): number =>
  heights.reduce((low, height) => Math.min(low, height), 0);
