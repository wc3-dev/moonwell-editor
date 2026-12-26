/**
 * Draws one model by itself on a WebGL2 context, with what draws the models of a map (models.ts). A lamp at the camera's
 * upper left lights it, so a side it turns to the user is never dark.
 */
import { mat4, vec3 } from "gl-matrix";
import type { GraphicsMode } from "../../bridge/index.ts";
import { eye, type Lens, towardCamera, type View, viewProjection } from "../camera.ts";
import type { Terrain } from "../terrain.ts";
import type { Batch } from "./batches.ts";
import { setBlending } from "./canvas.ts";
import { Land } from "./land.ts";
import { type Lighting, lighting } from "./lighting.ts";
import { mirroredTable } from "./mirrored.ts";
import { ModelKit } from "./modelKit.ts";
import type { Files } from "./modelStore.ts";
import { ModelLayer } from "./models.ts";
import { ShadowMap } from "./shadows.ts";
import { dropSky, plainSky, skyTurn } from "./sky.ts";
import { Target } from "./target.ts";

/** The lamp: how far to the camera's right, up and toward it, and its light, as a map's light at noon is given. */
const lamp = [-0.4, 0.5, 0.75] as const;
const light = {
  sd: { color: [0.55, 0.55, 0.55], ambient: [0.6, 0.6, 0.6], sky: 0 },
  hd: { color: [1, 1, 1], ambient: [0.25, 0.25, 0.25], sky: 0.5 },
};

/** A model by itself stands on no ground, which only cliffs need. */
const nowhere: Terrain = {
  columns: 2,
  rows: 2,
  left: 0,
  bottom: 0,
  ground: new Float32Array(4),
  relief: new Float32Array(4),
  water: new Float32Array(4).fill(Number.NaN),
  layers: new Uint8Array(8),
  tiles: new Uint8Array(1),
  shadows: new Uint8Array(16),
};

/** What a drawing tells the view it draws for. */
export type Tells = {
  /** More of the model is there: draw another frame. */
  arrived(): void;
  /** Nothing of the model shows. */
  nothing(): void;
};

/** A picture to draw: what the camera sees, on a canvas of so many pixels, of a moment in seconds, on an sRGB colour. */
export type Picture = {
  view: View;
  lens: Lens;
  width: number;
  height: number;
  time: number;
  background: readonly [number, number, number];
};

export class ModelDrawing {
  readonly #gl: WebGL2RenderingContext;
  readonly #land: Land;
  readonly #kit: ModelKit;
  readonly #layer: ModelLayer;
  readonly #target: Target;
  readonly #light: Lighting;
  readonly #noShadow: ShadowMap;

  constructor(gl: WebGL2RenderingContext, mode: GraphicsMode, files: Files, tells: Tells) {
    const pbr = mode !== "sd";
    this.#gl = gl;
    gl.activeTexture(gl.TEXTURE0);
    gl.enable(gl.DEPTH_TEST);
    gl.depthFunc(gl.LEQUAL);
    setBlending(gl, pbr);
    this.#target = new Target(gl, false);
    this.#noShadow = new ShadowMap(gl, 1);
    const { color, ambient, sky } = light[pbr ? "hd" : "sd"];
    const { arrived, nothing } = tells;
    this.#light = {
      ...lighting({ toward: [...lamp], color, ambient, sky }, pbr, "units"),
      // A sampler of shadows must have a map to read.
      shadow: { texture: this.#noShadow.texture, matrix: mat4.create(), on: false },
      sky: pbr ? plainSky(gl) : null,
      mirrored: pbr ? mirroredTable(gl) : null,
    };
    this.#land = new Land(gl, nowhere, false);
    this.#kit = new ModelKit(gl, files, mode);
    this.#layer = new ModelLayer(gl, this.#land, this.#kit, arrived, nothing);
  }

  /** Draws this batch in place of the one before. What the two have in common stays loaded. Ends once all of it is there. */
  give(batch: Batch): Promise<void> {
    this.#layer.replace([batch]);
    return this.#layer.load([0, 0]);
  }

  /** Whether anything of the model moves, so that it must be drawn again each frame. */
  get moving(): boolean {
    return this.#layer.moves(() => true);
  }

  draw({ view, lens, width, height, time, background }: Picture): void {
    const camera = towardCamera(view);
    const [aside, up, ahead] = lamp;
    const toward = vec3.transformMat3(vec3.create(), [ahead, aside, up], camera);
    const [x = 0, y = 0, z = 1] = vec3.normalize(toward, toward);
    const lit: Lighting = {
      ...this.#light,
      toward: [x, y, z],
      skyTurn: skyTurn([x, y, z]),
      eye: eye(view),
    };
    this.#layer.time = time;
    this.#layer.camera = camera;
    this.#target.begin(width, height, background);
    this.#layer.draw(viewProjection(view, width, height, lens), lit, ["solid", "blended"]);
    this.#target.show();
    this.#gl.activeTexture(this.#gl.TEXTURE0);
  }

  dispose(): void {
    const { sky, mirrored } = this.#light;
    if (sky) dropSky(this.#gl, sky);
    this.#gl.deleteTexture(mirrored);
    this.#layer.dispose();
    this.#kit.dispose();
    this.#land.dispose();
    this.#noShadow.dispose();
    this.#target.dispose();
  }
}
