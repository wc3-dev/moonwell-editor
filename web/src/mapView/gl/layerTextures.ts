/** Loads the textures that a renderer's layers wait for. Each one that arrives asks for another frame. */
import type { CircleLayer } from "./circles.ts";
import type { DecalKind, DecalLayer } from "./decals.ts";
import type { GroundLayer, SheetKind } from "./ground.ts";
import type { Files } from "./modelStore.ts";
import { makeSky, type SkyMaps } from "./sky.ts";
import { loadTexture, type Make } from "./textureFile.ts";
import { makeGroundTexture, makeTexture, tiles } from "./textures.ts";
import { ripplesPath, type WaterLayer } from "./water.ts";

/** How long the sides of the images are at most that the ground shows with at first: it is all over the view, and has few. */
const groundSide = 512;

export class LayerTextures {
  private stopped = false;

  /** @param pbr Whether for HD or Definitive Edition, whose textures have others beside them. */
  constructor(
    private readonly gl: WebGL2RenderingContext,
    private readonly asks: Pick<Files, "read"> & { redraw(): void },
    private readonly pbr: boolean,
  ) {}

  /** Has what arrives from now on be dropped. */
  stop(): void {
    this.stopped = true;
  }

  /** Those of the ground that are not there yet. */
  ofGround(ground: GroundLayer): Promise<void>[] {
    return ground.wanted.flatMap((path) => {
      // Beside an HD texture lie its normal map and its roughness and metal.
      const { bumps, gloss } = this.beside(path);
      const kinds: [SheetKind, string][] = [["sheet", path]];
      if (bumps && gloss) kinds.push(["bumps", bumps], ["gloss", gloss]);
      return kinds.map(async ([kind, file]) => {
        const srgb = this.pbr && kind === "sheet";
        const make: Make = (bytes, texture) => makeGroundTexture(this.gl, bytes, srgb, texture);
        const sheet = await this.texture(file, make, groundSide);
        if (sheet) ground.setSheet(path, sheet, kind);
      });
    });
  }

  /** The pictures that lie on the ground and are not there yet. */
  ofDecals(layer: DecalLayer): Promise<void>[] {
    return layer.wanted.map(async (path) => {
      const files = Object.entries({ picture: path, ...this.beside(path) });
      const textures = await Promise.all(
        files.map(async ([kind, file]) => {
          const srgb = this.pbr && kind === "picture";
          const texture = await this.texture(file, (bytes, texture) =>
            makeTexture(this.gl, bytes, undefined, srgb, texture),
          );
          return [kind, texture] as const;
        }),
      );
      const made = textures.filter((each): each is [DecalKind, WebGLTexture] => each[1] !== null);
      if (made.length > 0) layer.take(path, Object.fromEntries(made));
    });
  }

  /** The frames of the water from one to before another, one after the other. */
  async ofWater(water: WaterLayer, from: number, to?: number): Promise<void> {
    const paths = water.framePaths(this.pbr).slice(from, to);
    for (const [index, path] of paths.entries()) {
      const frame = await this.texture(path, (bytes, texture) =>
        makeTexture(this.gl, bytes, tiles, this.pbr, texture),
      );
      if (frame) water.setFrame(from + index, frame);
    }
  }

  /** The water's normal map, which Classic has none of. */
  async ripples(water: WaterLayer): Promise<void> {
    if (!this.pbr) return;
    const ripples = await this.texture(ripplesPath, (bytes, texture) =>
      makeTexture(this.gl, bytes, tiles, false, texture),
    );
    if (ripples) water.setRipples(ripples);
  }

  async ofCircles(circles: CircleLayer): Promise<void> {
    for (const [index, path] of circles.files.entries()) {
      const picture = await this.texture(path, (bytes) => makeTexture(this.gl, bytes));
      if (picture) circles.take(index, picture);
    }
  }

  /** An environment map; null for no file, and for one that cannot be read. */
  async sky(path: string): Promise<SkyMaps | null> {
    if (!path) return null;
    const make = (bytes: Uint8Array) => (this.stopped ? null : makeSky(this.gl, bytes));
    const made = await this.asks.read(path, make).catch(() => null);
    if (made) this.asks.redraw();
    return made;
  }

  // Where the normal map and the roughness and metal of a texture of the ground are; none beside one of Classic's.
  private beside(path: string): { bumps?: string; gloss?: string } {
    const map = (name: string) => path.replace(/_diffuse(\.[a-z]+)$/i, `_${name}$1`);
    return this.pbr && map("normal") !== path ? { bumps: map("normal"), gloss: map("orm") } : {};
  }

  // The texture of a file, which then asks to be drawn; null for no file, one that cannot be read, or once stopped.
  private async texture(path: string, make: Make, side?: number): Promise<WebGLTexture | null> {
    if (!path) return null;
    const now: Make = (bytes, texture) => (this.stopped ? null : make(bytes, texture));
    const made = await loadTexture(this.asks, path, now, () => this.asks.redraw(), side);
    if (made) this.asks.redraw();
    return made;
  }
}
