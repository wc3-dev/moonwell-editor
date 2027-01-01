import type { GraphicsMode } from "../bridge/index.ts";
import { singleBatch } from "./gl/batches.ts";
import { teamColor } from "./gl/color.ts";
import { GlHost } from "./gl/host.ts";
import { ModelDrawing, type Picture } from "./gl/modelDrawing.ts";
import {
  filledIn,
  framingIn,
  front,
  lens,
  modelFrom,
  modelIn,
  poseOf,
  type ReadFile,
  type ShownModel,
  viewOf,
} from "./lone.ts";
import { sequenceFor } from "./model/mdx.ts";
import type { MapModel } from "./model/model.ts";

/** The colour behind a model, each part of it from 0 to 1. */
type Color = readonly [red: number, green: number, blue: number];

/** What the canvas has now: the model whose turn it is, and what draws it, which stays for others of the same mode. */
type Now = { path: string; model: MapModel };

/** How long the sides of a texture's images are at most: it never gets larger ones, for which a picture has no room. */
const textureSide = 512;

/** After how many pictures everything is made anew: until then the card keeps the textures of each. */
const most = 16;

/**
 * Small pictures of models, for lists of what has no icon. They are drawn as the map draws them, one after another on one
 * canvas, as a page may have only so many. Whoever asks for a picture keeps it.
 */
export class ModelPictures {
  readonly #canvas = document.createElement("canvas");
  readonly #gl: GlHost;
  readonly #read: ReadFile;
  readonly #files: () => unknown;
  #drawing: ModelDrawing | null = null;
  #mode: GraphicsMode = "sd";
  /** The files that it has loaded models and textures of. */
  #loadedOf: unknown = null;
  #drawn = 0;
  #now: Now | null = null;
  /** The one before, as the canvas draws one at a time. */
  #before: Promise<unknown> = Promise.resolve();

  /**
   * @param read Reads a file of the map or the game.
   * @param files Gives another value once there may be other files at the same paths.
   */
  constructor(read: ReadFile, files: () => unknown) {
    this.#read = read;
    this.#files = files;
    this.#gl = new GlHost(this.#canvas, this.#build);
  }

  /**
   * The address of a picture of a model, so many pixels wide and high, with the picture itself in it; null when it cannot be read, or
   * nothing of it shows. While the graphics card is away it waits for that.
   */
  draw(shown: ShownModel, size: number, background: Color): Promise<string | null> {
    const picture = this.#before.then(() => this.#draw(shown, size, background));
    this.#before = picture.catch(() => {});
    return picture;
  }

  async #draw(shown: ShownModel, size: number, background: Color): Promise<string | null> {
    const { path, mode } = shown;
    const files = this.#files();
    const file = await modelFrom(this.#read, shown);
    if (typeof file === "string") return null;
    const animation = sequenceFor(
      file.Sequences.map(({ Name }) => Name),
      "stand",
    );
    const pose = poseOf(animation);
    const model = modelIn(file, pose, mode);
    if (!model) return null;
    this.#now = { path, model };
    this.#drawn++;
    const isOther = this.#mode !== mode || this.#loadedOf !== files;
    if (!this.#drawing || isOther || this.#drawn >= most) {
      this.#drawn = 0;
      this.#mode = mode;
      this.#loadedOf = files;
      this.#gl.make();
    }
    const texture = filledIn(file, shown.texture);
    const { Name } = file.Sequences[animation] ?? {};
    const batch = singleBatch(path, texture, pose, teamColor(0), Name);
    const picture: Picture = {
      view: viewOf(framingIn(file, model, animation), front.yaw, front.pitch),
      lens,
      width: size,
      height: size,
      time: 0,
      background,
    };
    while (true) {
      await this.#gl.back();
      const drawing = this.#drawing;
      if (!drawing) return null;
      await drawing.give(batch);
      const made = this.#drawing === drawing ? this.#made(drawing, picture) : null;
      // Unless the card was taken away meanwhile: then it is drawn again once that is back.
      if (this.#drawing === drawing && !this.#gl.isLost) return made;
    }
  }

  /** Draws a picture and gives its address; null when nothing shows on it. */
  #made(drawing: ModelDrawing, picture: Picture): string | null {
    const canvas = this.#canvas;
    canvas.width = picture.width;
    canvas.height = picture.height;
    drawing.draw(picture);
    if (this.#isEmpty(picture.width)) return null;
    // At once: a canvas is empty again once the page has been drawn. `toBlob` waits up to a second for a moment without work,
    // which a page with a large map hardly has.
    return canvas.toDataURL();
  }

  /** Whether the canvas has one colour all over, as an effect leaves it that has not begun. */
  #isEmpty(size: number): boolean {
    const { gl } = this.#gl;
    const pixels = new Uint32Array(size * size);
    gl?.readPixels(0, 0, size, size, gl.RGBA, gl.UNSIGNED_BYTE, new Uint8Array(pixels.buffer));
    return pixels.every((pixel) => pixel === pixels[0]);
  }

  readonly #build = (gl: WebGL2RenderingContext): (() => void) => {
    const mode = this.#mode;
    const drawing = new ModelDrawing(
      gl,
      mode,
      {
        read: async (path, use, { classic, side, later } = {}) =>
          later
            ? null
            : this.#read(path, classic ? "sd" : mode, use, { side: side && textureSide }),
        sharper: () => {},
        model: (path, _, classic) =>
          path === this.#now?.path && !classic ? this.#now.model : undefined,
      },
      { arrived: () => {}, nothing: () => {} },
    );
    this.#drawing = drawing;
    return () => {
      this.#drawing = null;
      drawing.dispose();
    };
  };
}
