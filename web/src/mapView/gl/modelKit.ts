/** What all layers of models on a graphics context draw with: the shaders, and the models and textures, each there once. */
import type { GraphicsMode } from "../../bridge/index.ts";
import { CastPass } from "./castPass.ts";
import { ModelPass } from "./modelPass.ts";
import { type Files, ModelStore } from "./modelStore.ts";
import { ParticlePass } from "./particles.ts";
import { plainTexture } from "./program.ts";

export class ModelKit {
  /** Whether it lights as HD and Definitive Edition do, in linear colour. */
  readonly pbr: boolean;
  readonly store: ModelStore;
  readonly geosets: ModelPass;
  /** What a layer shows whose texture is missing: white in Classic, black in the others (seen in 3.0.1). */
  readonly missing: WebGLTexture;
  readonly #gl: WebGL2RenderingContext;
  #particles: ParticlePass | null = null;
  #cast: CastPass | null = null;

  constructor(gl: WebGL2RenderingContext, files: Files, mode: GraphicsMode) {
    this.#gl = gl;
    this.pbr = mode !== "sd";
    this.store = new ModelStore(gl, files, mode);
    this.geosets = new ModelPass(gl);
    this.missing = plainTexture(gl, this.pbr ? [0, 0, 0, 255] : [255, 255, 255, 255]);
  }

  /** What draws the particles, made for the first model that gives off any. */
  get particles(): ParticlePass {
    this.#particles ??= new ParticlePass(this.#gl);
    return this.#particles;
  }

  /** What draws the shadows models cast, made for the first that does. */
  get cast(): CastPass {
    this.#cast ??= new CastPass(this.#gl);
    return this.#cast;
  }

  dispose(): void {
    this.#particles?.dispose();
    this.#cast?.dispose();
    this.geosets.dispose();
    this.store.dispose();
    this.#gl.deleteTexture(this.missing);
  }
}
