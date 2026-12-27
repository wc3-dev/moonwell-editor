/** The models and textures on the graphics card, each loaded once however many batches draw it. */
import type { GraphicsMode, Reading, Use } from "../../bridge/index.ts";
import type { LayerTexture } from "../model/layers.ts";
import type { MapGeoset, MapModel, Pose } from "../model/model.ts";
import { readApart } from "../model/modelReader.ts";
import { particleCorners, slotFloats } from "./particles.ts";
import { attributes } from "./posed.ts";
import { floatTexture } from "./program.ts";
import { loadTexture } from "./textureFile.ts";
import { dropTexture, isClear, makeTexture } from "./textures.ts";

/** A geoset on the card: its vertices, and the triangles between them. */
export type GeosetBuffers = { vao: WebGLVertexArrayObject; triangles: WebGLBuffer };

/** An emitter's particles on the card: their corners, how many indices make their triangles, and when each is born. */
export type EmitterBuffers = { vao: WebGLVertexArrayObject; count: number; births: WebGLTexture };

/**
 * A model on the card: its geosets' vertices and its emitters' particles, in the model's order, and its animation's frames, a
 * row each.
 */
export type StoredModel = {
  model: MapModel;
  buffers: GeosetBuffers[];
  emitters: EmitterBuffers[];
  /** The poses of its bones; null for a model that is stored as it stands. */
  poses: WebGLTexture | null;
  looks: WebGLTexture;
};

/** How a file is read: Classic's own with `classic`, whatever the mode. */
export type FileReading = Pick<Reading, "side" | "later"> & { classic?: boolean };

/** How the files are read, and who hears of those that are not there. */
export type Files = {
  /**
   * What `use` makes of the bytes of a file of the map or the game, by its path, which are gone once it returns; null for no
   * such file.
   */
  read<T>(path: string, use: Use<T>, how?: FileReading): Promise<T | null>;
  /** Is told when a texture has got its largest images. */
  sharper(): void;
  /** A model that is at hand already, in a pose; without it, and where it gives undefined, a model is loaded. */
  model?(path: string, pose: Pose, classic: boolean): MapModel | undefined;
  /** Is told of a texture that cannot be read. */
  missing?(path: string): void;
};

/** What the view draws of the model at a path in a pose; null when it is missing or cannot be read. */
export async function loadModel(
  { read }: Pick<Files, "read">,
  path: string,
  pose: Pose,
  mode: GraphicsMode,
  classic: boolean,
): Promise<MapModel | null> {
  const use = (bytes: Uint8Array) => readApart(bytes, pose, mode);
  return await read(path, use, { classic }).catch(() => null);
}

export class ModelStore {
  private readonly models = new Map<string, Promise<StoredModel | null>>();
  private readonly textures = new Map<string, Promise<WebGLTexture | null>>();
  private readonly buffers: WebGLBuffer[] = [];
  private readonly arrays: WebGLVertexArrayObject[] = [];
  private readonly frames: WebGLTexture[] = [];
  /** The textures that show nothing anywhere. */
  private readonly clear = new WeakSet<WebGLTexture>();
  private stopped = false;

  constructor(
    private readonly gl: WebGL2RenderingContext,
    private readonly files: Files,
    private readonly mode: GraphicsMode,
  ) {}

  /** The model at a path in a pose, Classic's with `classic`; null when it is missing or cannot be read. */
  model(path: string, pose: Pose, classic: boolean): Promise<StoredModel | null> {
    const key = JSON.stringify([classic, path, pose]).toLowerCase();
    let known = this.models.get(key);
    if (!known) {
      const { files, mode } = this;
      const read = async () =>
        files.model?.(path, pose, classic) ?? loadModel(files, path, pose, mode, classic);
      known = read().then((model) => (model && !this.stopped ? this.stored(model) : null));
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
    let known = this.textures.get(key);
    if (!known) {
      known = this.read(paths, { across, down }, srgb);
      this.textures.set(key, known);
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
    const make = (bytes: Uint8Array, before?: WebGLTexture) => {
      const made = this.stopped ? null : makeTexture(this.gl, bytes, repeats, srgb, before);
      if (made && isClear(bytes)) this.clear.add(made);
      return made;
    };
    for (const path of paths) {
      if (this.stopped) return null;
      const made = await loadTexture(this.files, path, make, () => this.files.sharper());
      if (made) return made;
    }
    const [first] = paths;
    if (first !== undefined && !this.stopped) this.files.missing?.(first);
    return null;
  }

  private stored(model: MapModel): StoredModel {
    const { gl } = this;
    const { bones, boneTexels, poses, poseFrames, looks, values, frames } = model.animation;
    return {
      model,
      buffers: model.geosets.map((geoset) => this.geoset(geoset)),
      emitters: model.emitters.map((emitter) => {
        const { corners, indices } = particleCorners(emitter);
        const vao = this.array([[attributes.position, corners, slotFloats]]);
        this.buffer(gl.ELEMENT_ARRAY_BUFFER, indices);
        gl.bindVertexArray(null);
        const births = floatTexture(gl, emitter.births.length, 1, emitter.births);
        this.frames.push(births);
        return { vao, count: indices.length, births };
      }),
      poses: bones > 0 ? this.rows(bones * boneTexels, poseFrames, poses) : null,
      looks: this.rows(looks, Math.min(frames, values.length / Math.max(looks * 4, 1)), values),
    };
  }

  // A vertex array of a geoset.
  private geoset(geoset: MapGeoset): GeosetBuffers {
    const { gl } = this;
    const { positions, normals, tangents, coordinates, bones, weights, indices } = geoset;
    const [first = new Float32Array(), second = first] = coordinates;
    const vao = this.array([
      [attributes.position, positions, 3],
      [attributes.normal, normals, 3],
      ...(tangents ? [[attributes.tangent, tangents, 4] as const] : []),
      [attributes.coordinates, first, 2],
      [attributes.moreCoordinates, second, 2],
    ]);
    this.buffer(gl.ARRAY_BUFFER, bones);
    gl.enableVertexAttribArray(attributes.bones);
    gl.vertexAttribIPointer(attributes.bones, 4, gl.UNSIGNED_SHORT, 0, 0);
    this.buffer(gl.ARRAY_BUFFER, weights);
    gl.enableVertexAttribArray(attributes.weights);
    gl.vertexAttribPointer(attributes.weights, 4, gl.UNSIGNED_BYTE, true, 0, 0);
    const triangles = this.buffer(gl.ELEMENT_ARRAY_BUFFER, indices);
    gl.bindVertexArray(null);
    return { vao, triangles };
  }

  // A vertex array with these lists of numbers at these places, so many a vertex; it stays bound.
  private array(
    lists: readonly (readonly [place: number, numbers: Float32Array, size: number])[],
  ): WebGLVertexArrayObject {
    const { gl } = this;
    const vao = gl.createVertexArray();
    this.arrays.push(vao);
    gl.bindVertexArray(vao);
    for (const [place, numbers, size] of lists) {
      this.buffer(gl.ARRAY_BUFFER, numbers);
      gl.enableVertexAttribArray(place);
      gl.vertexAttribPointer(place, size, gl.FLOAT, false, 0, 0);
    }
    return vao;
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
    for (const array of this.arrays) gl.deleteVertexArray(array);
    for (const buffer of this.buffers) gl.deleteBuffer(buffer);
    for (const texture of this.frames) gl.deleteTexture(texture);
    for (const made of this.textures.values())
      void made.then((texture) => dropTexture(gl, texture));
  }
}
