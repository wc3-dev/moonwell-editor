/** Loads the textures that a renderer's layers wait for. Each one that arrives asks for another frame. */
import type { CircleLayer } from "./circles.ts";
import type { DecalKind, DecalLayer } from "./decals.ts";
import type { GroundLayer, SheetKind } from "./ground.ts";
import type { Files } from "./modelStore.ts";
import { makeSky, type SkyMaps } from "./sky.ts";
import { loadTexture, type Make } from "./textureFile.ts";
import { dropTexture, makeGroundTexture, makeTexture, tiles } from "./textures.ts";
import { ripplesPath, type WaterLayer } from "./water.ts";

/** How long the sides of the images are at most that the ground shows with at first: it is all over the view, and has few. */
const groundSide = 512;

export class LayerTextures {
  private stopped = false;
  /** What is on its way for each layer, by a name for it. */
  private readonly coming = new WeakMap<object, Map<string, Promise<void>>>();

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
      const lacking = kinds.filter(([kind]) => ground.lacks(path, kind));
      return lacking.map(([kind, file]) => {
        const srgb = this.pbr && kind === "sheet";
        const make: Make = (bytes, texture) => makeGroundTexture(this.gl, bytes, srgb, texture);
        const take = (sheet: WebGLTexture) => ground.setSheet(path, sheet, kind);
        return this.once(ground, `${kind} ${path}`, () => this.give(take, file, make, groundSide));
      });
    });
  }

  /** The pictures that lie on the ground and are not there yet. */
  ofDecals(layer: DecalLayer): Promise<void>[] {
    return layer.wanted.map((path) => this.once(layer, path, () => this.decal(layer, path)));
  }

  private async decal(layer: DecalLayer, path: string): Promise<void> {
    const made: Partial<Record<DecalKind, WebGLTexture>> = {};
    const files = Object.entries({ picture: path, ...this.beside(path) }) as [DecalKind, string][];
    await Promise.all(
      files.map(([kind, file]) => {
        const srgb = this.pbr && kind === "picture";
        const make: Make = (bytes, texture) =>
          makeTexture(this.gl, bytes, undefined, srgb, texture);
        const take = (texture: WebGLTexture) => {
          made[kind] = texture;
        };
        return this.give(take, file, make);
      }),
    );
    const all = Object.values(made);
    // One of them can have come before it was stopped, and another after.
    if (this.stopped) for (const texture of all) dropTexture(this.gl, texture);
    else if (all.length > 0) layer.take(path, made);
  }

  /** The frames of the water from one to before another, one after the other. */
  async ofWater(water: WaterLayer, from: number, to?: number): Promise<void> {
    const paths = water.framePaths(this.pbr).slice(from, to);
    for (const [index, path] of paths.entries()) {
      const make: Make = (bytes, texture) => makeTexture(this.gl, bytes, tiles, this.pbr, texture);
      await this.give((frame) => water.setFrame(from + index, frame), path, make);
    }
  }

  /** The water's normal map, which Classic has none of. */
  async ripples(water: WaterLayer): Promise<void> {
    if (!this.pbr) return;
    const make: Make = (bytes, texture) => makeTexture(this.gl, bytes, tiles, false, texture);
    await this.give((ripples) => water.setRipples(ripples), ripplesPath, make);
  }

  async ofCircles(circles: CircleLayer): Promise<void> {
    for (const [index, path] of circles.files.entries()) {
      const make: Make = (bytes, texture) => makeTexture(this.gl, bytes, undefined, false, texture);
      await this.give((picture) => circles.take(index, picture), path, make);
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

  // Gives the texture of a file, and asks for another frame with it; nothing for no file, or one that cannot be read.
  private async give(
    take: (texture: WebGLTexture) => void,
    path: string,
    make: Make,
    side?: number,
  ): Promise<void> {
    if (!path) return;
    const now: Make = (bytes, texture) => (this.stopped ? null : make(bytes, texture));
    const made = await loadTexture(this.asks, path, now, () => this.asks.redraw(), side);
    if (!made) return;
    if (this.stopped) {
      // Nobody is there to have it any more.
      dropTexture(this.gl, made);
      return;
    }
    take(made);
    this.asks.redraw();
  }

  // Loads something for a layer, unless it is on its way already: then this ends with that.
  private once(layer: object, name: string, load: () => Promise<void>): Promise<void> {
    const coming = this.coming.get(layer) ?? new Map<string, Promise<void>>();
    this.coming.set(layer, coming);
    const loading = coming.get(name) ?? load().finally(() => coming.delete(name));
    coming.set(name, loading);
    return loading;
  }
}
