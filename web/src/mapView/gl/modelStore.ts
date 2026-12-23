/** The models and textures on the graphics card, each loaded once however many batches draw it. */
import type { GraphicsMode } from "../../bridge/index.ts";
import type { LayerTexture } from "../model/layers.ts";
import { loadModel, type MapModel, type Pose } from "../model/model.ts";
import { attributes } from "./modelShader.ts";
import { particleCorners, slotFloats } from "./particles.ts";
import { floatTexture } from "./program.ts";
import { isClear, makeTexture } from "./textures.ts";

/** A geoset's vertices on the card. */
export type GeosetBuffers = {
  positions: WebGLBuffer;
  normals: WebGLBuffer;
  tangents: WebGLBuffer | null;
  coordinates: WebGLBuffer[];
  bones: WebGLBuffer;
  weights: WebGLBuffer;
  indices: WebGLBuffer;
};

/** An emitter's particles on the card: their corners, how many indices make their triangles, and when each is born. */
export type EmitterBuffers = {
  corners: WebGLBuffer;
  indices: WebGLBuffer;
  count: number;
  births: WebGLTexture;
};

/** A model on the card: its geosets' vertices and its emitters' particles, in the model's order, and its animation's frames, a row each. */
export type StoredModel = {
  model: MapModel;
  buffers: GeosetBuffers[];
  emitters: EmitterBuffers[];
  /** The poses of its bones; null for a model that is stored as it stands. */
  poses: WebGLTexture | null;
  looks: WebGLTexture;
};

export class ModelStore {
  private readonly models = new Map<string, Promise<StoredModel | null>>();
  private readonly files = new Map<string, Promise<WebGLTexture | null>>();
  private readonly buffers: WebGLBuffer[] = [];
  private readonly frames: WebGLTexture[] = [];
  /** The textures that show nothing anywhere. */
  private readonly clear = new WeakSet<WebGLTexture>();
  private stopped = false;

  constructor(
    private readonly gl: WebGL2RenderingContext,
    /** The address of a file of the map or the game, by its path, and whether Classic's is asked for whatever the mode. */
    private readonly url: (path: string, classic?: boolean) => string,
    private readonly mode: GraphicsMode,
  ) {}

  /** The model at a path in a pose, Classic's with `classic`; null when it is missing or cannot be read. */
  model(path: string, pose: Pose, classic: boolean): Promise<StoredModel | null> {
    const key = [classic, path, ...pose].join("|").toLowerCase();
    let known = this.models.get(key);
    if (!known) {
      known = loadModel(this.url(path, classic), pose, this.mode).then((model) =>
        model && !this.stopped ? this.stored(model) : null,
      );
      this.models.set(key, known);
    }
    return known;
  }

  /**
   * The first of a layer's texture's files that loads, read as linear colour with `srgb`; null for none. It repeats as the
   * model's file says of the texture.
   */
  texture(
    paths: readonly string[],
    { across, down }: Pick<LayerTexture, "across" | "down">,
    srgb: boolean,
  ): Promise<WebGLTexture | null> {
    if (paths.length === 0) return Promise.resolve(null);
    const key = [srgb, across, down, ...paths].join("|").toLowerCase();
    let known = this.files.get(key);
    if (!known) {
      known = this.read(paths, { across, down }, srgb);
      this.files.set(key, known);
    }
    return known;
  }

  /** Whether a texture shows nothing, however it blends. */
  isClear(texture: WebGLTexture): boolean {
    return this.clear.has(texture);
  }

  private async read(
    paths: readonly string[],
    repeats: { across: boolean; down: boolean },
    srgb: boolean,
  ): Promise<WebGLTexture | null> {
    for (const path of paths) {
      try {
        const response = await fetch(this.url(path));
        if (!response.ok) continue;
        const data = await response.arrayBuffer();
        const made = this.stopped ? null : makeTexture(this.gl, data, repeats, srgb);
        if (made && isClear(data)) this.clear.add(made);
        if (made) return made;
      } catch {
        // the next file, if any
      }
    }
    return null;
  }

  private stored(model: MapModel): StoredModel {
    const { gl } = this;
    const list = (data: AllowSharedBufferSource) => this.buffer(gl.ARRAY_BUFFER, data);
    const { bones, boneTexels, poses, poseFrames, looks, values, frames } = model.animation;
    return {
      model,
      buffers: model.geosets.map((geoset) => ({
        positions: list(geoset.positions),
        normals: list(geoset.normals),
        tangents: geoset.tangents && list(geoset.tangents),
        coordinates: geoset.coordinates.map((set) => list(set)),
        bones: list(geoset.bones),
        weights: list(geoset.weights),
        indices: this.buffer(gl.ELEMENT_ARRAY_BUFFER, geoset.indices),
      })),
      emitters: model.emitters.map((emitter) => {
        const { corners, indices } = particleCorners(emitter);
        const made = this.buffer(gl.ELEMENT_ARRAY_BUFFER, indices);
        const births = floatTexture(gl, emitter.births.length, 1, emitter.births);
        this.frames.push(births);
        return { corners: list(corners), indices: made, count: indices.length, births };
      }),
      poses: bones > 0 ? this.rows(bones * boneTexels, poseFrames, poses) : null,
      looks: this.rows(looks, Math.min(frames, values.length / Math.max(looks * 4, 1)), values),
    };
  }

  private buffer(target: number, data: AllowSharedBufferSource): WebGLBuffer {
    const { gl } = this;
    const buffer = gl.createBuffer();
    gl.bindBuffer(target, buffer);
    gl.bufferData(target, data, gl.STATIC_DRAW);
    this.buffers.push(buffer);
    return buffer;
  }

  // Frames of numbers as a texture, a row a frame; a texel at least, for a model that draws nothing.
  private rows(width: number, height: number, values: Float32Array): WebGLTexture {
    const { gl } = this;
    const texture = gl.createTexture();
    const [across, down] = [Math.max(width, 1), Math.max(height, 1)];
    const data = values.length > 0 ? values : null;
    gl.bindTexture(gl.TEXTURE_2D, texture);
    gl.pixelStorei(gl.UNPACK_ALIGNMENT, 1);
    gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA32F, across, down, 0, gl.RGBA, gl.FLOAT, data);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.NEAREST);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.NEAREST);
    this.frames.push(texture);
    return texture;
  }

  dispose(): void {
    const { gl } = this;
    this.stopped = true;
    for (const buffer of this.buffers) gl.deleteBuffer(buffer);
    for (const texture of this.frames) gl.deleteTexture(texture);
    for (const file of this.files.values()) void file.then((made) => gl.deleteTexture(made));
  }
}

/** The numbers an instance has for each attribute: where they begin, and how many. */
const perCopy = [
  ...[0, 1, 2, 3].map((column) => [attributes.matrix + column, 4, column * 4] as const),
  [attributes.tint, 3, 16],
  [attributes.team, 3, 19],
  [attributes.number, 1, 22],
] as const;

/** A vertex array of a geoset's vertices and a batch's copies, `stride` numbers each. */
export function vertexArray(
  gl: WebGL2RenderingContext,
  buffers: GeosetBuffers,
  copies: WebGLBuffer | null,
  stride: number,
): WebGLVertexArrayObject {
  const made = gl.createVertexArray();
  gl.bindVertexArray(made);
  const list = (place: number, buffer: WebGLBuffer | null | undefined, size: number) => {
    if (!buffer) return;
    gl.bindBuffer(gl.ARRAY_BUFFER, buffer);
    gl.enableVertexAttribArray(place);
    gl.vertexAttribPointer(place, size, gl.FLOAT, false, 0, 0);
  };
  list(attributes.position, buffers.positions, 3);
  list(attributes.normal, buffers.normals, 3);
  list(attributes.tangent, buffers.tangents, 4);
  list(attributes.coordinates, buffers.coordinates[0], 2);
  list(attributes.moreCoordinates, buffers.coordinates[1] ?? buffers.coordinates[0], 2);
  gl.bindBuffer(gl.ARRAY_BUFFER, buffers.bones);
  gl.enableVertexAttribArray(attributes.bones);
  gl.vertexAttribIPointer(attributes.bones, 4, gl.UNSIGNED_SHORT, 0, 0);
  gl.bindBuffer(gl.ARRAY_BUFFER, buffers.weights);
  gl.enableVertexAttribArray(attributes.weights);
  gl.vertexAttribPointer(attributes.weights, 4, gl.UNSIGNED_BYTE, true, 0, 0);
  bindCopies(gl, copies, stride);
  gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, buffers.indices);
  gl.bindVertexArray(null);
  return made;
}

/** A vertex array of an emitter's particles and a batch's copies, `stride` numbers each. */
export function particleArray(
  gl: WebGL2RenderingContext,
  { corners, indices }: EmitterBuffers,
  copies: WebGLBuffer | null,
  stride: number,
): WebGLVertexArrayObject {
  const made = gl.createVertexArray();
  gl.bindVertexArray(made);
  gl.bindBuffer(gl.ARRAY_BUFFER, corners);
  gl.enableVertexAttribArray(attributes.position);
  gl.vertexAttribPointer(attributes.position, slotFloats, gl.FLOAT, false, 0, 0);
  bindCopies(gl, copies, stride);
  gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, indices);
  gl.bindVertexArray(null);
  return made;
}

function bindCopies(gl: WebGL2RenderingContext, copies: WebGLBuffer | null, stride: number): void {
  gl.bindBuffer(gl.ARRAY_BUFFER, copies);
  for (const [place, size, from] of perCopy) {
    gl.enableVertexAttribArray(place);
    gl.vertexAttribPointer(place, size, gl.FLOAT, false, stride * 4, from * 4);
    gl.vertexAttribDivisor(place, 1);
  }
}
