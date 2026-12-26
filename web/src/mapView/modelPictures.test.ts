// @vitest-environment jsdom
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { Batch } from "./gl/batches.ts";
import type { Picture } from "./gl/modelDrawing.ts";
import type { Files } from "./gl/modelStore.ts";
import { ModelPictures } from "./modelPictures.ts";

/** Stands in for what draws: what it was made with, and what it drew. */
type Drawer = { mode: string; given: Batch[]; pictures: Picture[]; gone: boolean };
const drawers = vi.hoisted((): Drawer[] => []);

vi.mock("./gl/modelDrawing.ts", () => ({
  ModelDrawing: class {
    given: Batch[] = [];
    pictures: Picture[] = [];
    gone = false;
    constructor(
      _: unknown,
      readonly mode: string,
      readonly files: Files,
    ) {
      drawers.push(this);
    }
    async give(batch: Batch) {
      if (this.files.model?.(batch.model, batch.pose, false)) this.given.push(batch);
    }
    draw = (picture: Picture) => this.pictures.push(picture);
    dispose() {
      this.gone = true;
    }
  },
}));
vi.mock("./model/mdx.ts", async (original) => ({
  ...(await original<object>()),
  readModel: () => ({
    Sequences: [{ Name: "Stand", Interval: [0, 1000] }],
    Textures: [{ ReplaceableId: 31 }],
    Materials: [{ Layers: [{ FilterMode: 0, TextureID: 0 }] }],
    Geosets: [],
    GeosetAnims: [],
    Nodes: [],
  }),
}));

/** What the canvas has after a picture is drawn. */
const canvas = { empty: false };
const gl = {
  isContextLost: () => false,
  getExtension: () => null,
  readPixels: (...[, , , , , , pixels]: [...number[], Uint8Array][]) => {
    if (!canvas.empty) (pixels as unknown as Uint8Array)[0] = 255;
  },
};
const asked: string[] = [];

beforeEach(() => {
  drawers.length = 0;
  asked.length = 0;
  canvas.empty = false;
  vi.stubGlobal("fetch", async (url: string) => {
    asked.push(url);
    return new Response("", { status: url.includes("Gone") ? 404 : 200 });
  });
  HTMLCanvasElement.prototype.getContext = (() => gl) as never;
  HTMLCanvasElement.prototype.toDataURL = () => "data:picture";
});

const pictures = () => new ModelPictures((path, mode) => `${mode}:${path}`);
const tree = { path: "Tree.mdl", mode: "de", texture: null } as const;
const black = [0, 0, 0] as const;

describe("the pictures of models", () => {
  it("are drawn one after another, with what the game fills in", async () => {
    const all = pictures();
    const drawn = await Promise.all([
      all.draw(tree, 56, black),
      all.draw({ ...tree, path: "Bush.mdl", texture: "Bush.blp" }, 56, black),
    ]);
    expect(drawn).toEqual(["data:picture", "data:picture"]);
    expect(asked).toEqual(["de:Tree.mdl", "de:Bush.mdl"]);
    const [drawer] = drawers;
    expect(drawers).toHaveLength(1);
    expect(drawer?.given.map(({ model, texture }) => [model, texture])).toEqual([
      ["Tree.mdl", "ReplaceableTextures\\LordaeronTree\\LordaeronSummerTree.blp"],
      ["Bush.mdl", "Bush.blp"],
    ]);
    expect(drawer?.pictures[0]).toMatchObject({ width: 56, height: 56, background: black });
  });

  it("are none of a model that is not there, or of which nothing shows", async () => {
    const all = pictures();
    expect(await all.draw({ ...tree, path: "Gone.mdl" }, 56, black)).toBeNull();
    canvas.empty = true;
    expect(await all.draw(tree, 56, black)).toBeNull();
  });

  it("do not keep what they were drawn with, nor use it for another graphics mode", async () => {
    const all = pictures();
    for (let count = 0; count < 20; count++) await all.draw(tree, 56, black);
    expect(drawers.map(({ gone }) => gone)).toEqual([true, false]);
    await all.draw({ ...tree, mode: "sd" }, 56, black);
    expect(drawers.map(({ mode, gone }) => [mode, gone]).slice(1)).toEqual([
      ["de", true],
      ["sd", false],
    ]);
  });
});
