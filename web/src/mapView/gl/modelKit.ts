/** What all layers of models on a graphics context draw with: the shaders, and the models and textures, each there once. */
import type { GraphicsMode } from "../../bridge/index.ts";
import { DepthTrial } from "./ahead.ts";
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
  readonly particles: ParticlePass;
  /** What draws the shadows models cast. */
  readonly cast: CastPass;
  /** What draws how far they are ahead of them, and whether the card can go by that. */
  readonly shape: CastPass;
  readonly trial: DepthTrial;
  readonly #gl: WebGL2RenderingContext;

  constructor(gl: WebGL2RenderingContext, files: Files, mode: GraphicsMode) {
    this.#gl = gl;
    this.pbr = mode !== "sd";
    this.store = new ModelStore(gl, files, mode);
    this.geosets = new ModelPass(gl);
    this.particles = new ParticlePass(gl);
    this.cast = new CastPass(gl, "sun");
    this.shape = new CastPass(gl, "eye");
    this.trial = new DepthTrial(gl);
    this.missing = plainTexture(gl, this.pbr ? [0, 0, 0, 255] : [255, 255, 255, 255]);
  }

  dispose(): void {
    this.geosets.dispose();
    this.cast.dispose();
    this.shape.dispose();
    this.trial.dispose();
    this.store.dispose();
    this.#gl.deleteTexture(this.missing);
  }
}
