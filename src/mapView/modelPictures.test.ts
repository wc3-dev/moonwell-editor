// @vitest-environment jsdom
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { Batch } from "./gl/batches.ts";
import type { Picture } from "./gl/modelDrawing.ts";
import type { Files } from "./gl/modelStore.ts";
import { ModelPictures } from "./modelPictures.ts";

/** Stands in for what draws: what it was made with, and what it drew. */
type Drawer = {
  mode: string;
  files: Files;
  given: Batch[];
  pictures: Picture[];
  gone: boolean;
};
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
/** Whether the graphics card has taken the canvas's context away. */
const card = { away: false };
const gl = {
  isContextLost: () => card.away,
  getExtension: () => null,
  readPixels: (...[, , , , , , pixels]: [...number[], Uint8Array][]) => {
    if (!canvas.empty) (pixels as unknown as Uint8Array)[0] = 255;
  },
};
let element: HTMLCanvasElement;
/** The card takes the context away, as when Windows resets it, or gives it back. */
function reset(away: boolean): void {
  card.away = away;
  element.dispatchEvent(new Event(away ? "webglcontextlost" : "webglcontextrestored"));
}
const asked: string[] = [];
/** How long the sides of the textures' images were to be. */
const sides: (number | undefined)[] = [];

beforeEach(() => {
  drawers.length = 0;
  asked.length = 0;
  sides.length = 0;
  canvas.empty = false;
  card.away = false;
  HTMLCanvasElement.prototype.getContext = function (this: HTMLCanvasElement) {
    element = this;
    return gl;
  } as never;
  HTMLCanvasElement.prototype.toDataURL = () => "data:picture";
});

/** Which files there are. */
const files = { now: 0 };
const pictures = () =>
  new ModelPictures(
    async (path, mode, use, { side } = {}) => {
      asked.push(`${mode}:${path}`);
      sides.push(side);
      return path.includes("Gone") ? null : use(new Uint8Array());
    },
    () => files.now,
  );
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
    expect(drawers[0]?.given.map(({ animation }) => animation)).toEqual(["Stand", "Stand"]);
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

  it("take a texture once, no larger than a small picture has room for", async () => {
    await pictures().draw(tree, 56, black);
    const files = drawers[0]?.files;
    const use = () => "made";
    expect(await files?.read("Bark.blp", use, { side: 256 })).toBe("made");
    expect(await files?.read("Bark.blp", use, { later: true })).toBeNull();
    expect(await files?.read("Own.mdl", use, { classic: true })).toBe("made");
    expect(asked).toEqual(["de:Tree.mdl", "de:Bark.blp", "sd:Own.mdl"]);
    expect(sides).toEqual([undefined, 512, undefined]);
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

  it("are of the files as they are now", async () => {
    const all = pictures();
    await all.draw(tree, 56, black);
    files.now++;
    await all.draw(tree, 56, black);
    await all.draw(tree, 56, black);
    expect(drawers.map(({ gone, pictures }) => [gone, pictures.length])).toEqual([
      [true, 1],
      [false, 2],
    ]);
  });

  it("wait for a graphics card that is away, also when it goes while a model loads", async () => {
    const all = pictures();
    reset(true);
    let picture: string | null | undefined;
    const drawn = all.draw(tree, 56, black).then((made) => (picture = made));
    await new Promise((resolve) => setTimeout(resolve, 5));
    expect(picture).toBeUndefined();
    reset(false);
    expect(await drawn).toBe("data:picture");

    const { give } = drawers.at(-1) as unknown as { give: (batch: Batch) => Promise<void> };
    Object.assign(drawers.at(-1) ?? {}, {
      give: async (batch: Batch) => {
        await give.call(drawers.at(-1), batch);
        reset(true);
        setTimeout(() => reset(false), 5);
      },
    });
    expect(await all.draw(tree, 56, black)).toBe("data:picture");
  });
});
