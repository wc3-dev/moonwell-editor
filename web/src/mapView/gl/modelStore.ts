/** The models and textures on the graphics card, each loaded once however many batches draw it. */
import type { GraphicsMode, Reading, Use } from "../../bridge/index.ts";
import type { LayerTexture } from "../model/layers.ts";
import type { MapModel, Pose } from "../model/model.ts";
import { readApart } from "../model/modelReader.ts";
import { FrameStore, type Frames } from "./frames.ts";
import { particleCorners, slotFloats } from "./particles.ts";
import { attributes } from "./posed.ts";
import { floatTexture } from "./program.ts";
import { loadTexture } from "./textureFile.ts";
import { dropTexture, isClear, makeTexture } from "./textures.ts";
import { type GeosetPlace, VertexStore } from "./vertices.ts";

/** An emitter's particles on the card: their corners, how many indices make their triangles, and when each is born. */
export type EmitterBuffers = { vao: WebGLVertexArrayObject; count: number; births: WebGLTexture };

/** A model on the card: where its geosets and its animation's frames are, and its emitters' particles, in the model's order. */
export type StoredModel = {
  model: MapModel;
  geosets: GeosetPlace[];
  emitters: EmitterBuffers[];
  /** The poses of its bones; null for a model that is stored as it stands. */
  poses: Frames | null;
  looks: Frames;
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
  private readonly vertices: VertexStore;
  private readonly frames: FrameStore;
  /** What the emitters have. */
  private readonly buffers: WebGLBuffer[] = [];
  private readonly arrays: WebGLVertexArrayObject[] = [];
  private readonly births: WebGLTexture[] = [];
  /** The textures that show nothing anywhere. */
  private readonly clear = new WeakSet<WebGLTexture>();
  private stopped = false;

  constructor(
    private readonly gl: WebGL2RenderingContext,
    private readonly files: Files,
    private readonly mode: GraphicsMode,
  ) {
    this.vertices = new VertexStore(gl);
    this.frames = new FrameStore(gl);
  }

  /** Writes to the card what is new of the models, before something is drawn of them; gives the frames of them all. */
  send(): WebGLTexture | null {
    this.vertices.send();
    return this.frames.send();
  }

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
    const { bones, boneTexels, poses, looks, values } = model.animation;
    return {
      model,
      geosets: model.geosets.map((geoset) => this.vertices.put(geoset)),
      emitters: model.emitters.map((emitter) => {
        const { corners, indices } = particleCorners(emitter);
        const vao = gl.createVertexArray();
        this.arrays.push(vao);
        gl.bindVertexArray(vao);
        this.buffer(gl.ARRAY_BUFFER, corners);
        gl.enableVertexAttribArray(attributes.position);
        gl.vertexAttribPointer(attributes.position, slotFloats, gl.FLOAT, false, 0, 0);
        this.buffer(gl.ELEMENT_ARRAY_BUFFER, indices);
        gl.bindVertexArray(null);
        const births = floatTexture(gl, emitter.births.length, 1, emitter.births);
        this.births.push(births);
        return { vao, count: indices.length, births };
      }),
      poses: bones > 0 ? this.frames.put(poses, bones * boneTexels) : null,
      looks: this.frames.put(values, looks),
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

  dispose(): void {
    const { gl } = this;
    this.stopped = true;
    for (const array of this.arrays) gl.deleteVertexArray(array);
    for (const buffer of this.buffers) gl.deleteBuffer(buffer);
    for (const texture of this.births) gl.deleteTexture(texture);
    this.vertices.dispose();
    this.frames.dispose();
    for (const made of this.textures.values())
      void made.then((texture) => dropTexture(gl, texture));
  }
}
