import { mat4 } from "gl-matrix";
import { describe, expect, it, vi } from "vitest";
import type { PlacedThing } from "../../bridge/index.ts";
import type { MapModel } from "../model/model.ts";
import { footman } from "../testing.ts";
import { type Batch, thingBatches } from "./batches.ts";
import type { Land } from "./land.ts";
import type { Lighting } from "./lighting.ts";
import type { ModelKit } from "./modelKit.ts";
import type { StoredModel } from "./modelStore.ts";
import { ModelLayer } from "./models.ts";
import type { Standing } from "./posed.ts";
import { anyGl, type FakeFloats } from "./testing.ts";

vi.mock("./program.ts", async () => (await import("./testing.ts")).floatTextures);

/** A model of one triangle that reaches 100 over the ground, or of nothing. */
const triangle = (path: string) => {
  const positions = Float32Array.from([0, 0, 0, 100, 0, 0, 0, 0, 50]);
  const geosets = path.startsWith("Nothing")
    ? []
    : [{ solid: true, layers: [], positions, normals: positions, indices: [0, 1, 2] }];
  const animation = { frames: 1, poses: new Float32Array(), boneTexels: 0 };
  const model = { geosets, links: [], emitters: [], effects: false, animation };
  return { model: model as unknown as MapModel, buffers: [{}], emitters: [] };
};

/** A layer of models whose files arrive when the test says so, and what it draws of which of them. */
function layer() {
  const { gl, deleted } = anyGl();
  const arrivals = new Map<string, () => void>();
  const asked: string[] = [];
  const drawn: Standing[] = [];
  const kit = {
    pbr: false,
    store: {
      model: (path: string) => {
        asked.push(path);
        return new Promise((arrive) => {
          arrivals.set(path, () => arrive(triangle(path) as unknown as StoredModel));
        });
      },
      // Whatever has no layers shows as much as the test needs.
      isClear: () => false,
    },
    geosets: { begin: () => {}, use: (standing: Standing) => drawn.push(standing), draw: () => {} },
  };
  const land = { terrain: { left: 0, bottom: 0 }, textures: {}, reach: 0 } as unknown as Land;
  const failed = vi.fn();
  const made = new ModelLayer(gl, land, kit as unknown as ModelKit, () => {}, failed);
  const everything = mat4.ortho(mat4.create(), -5000, 5000, -5000, 5000, -5000, 5000);
  return {
    layer: made,
    asked,
    deleted,
    failed,
    arrive: async (path: string) => {
      arrivals.get(path)?.();
      await new Promise((resolve) => setTimeout(resolve));
    },
    /** Where along x the copies drawn stand, by the textures they are read from. */
    draw: () => {
      drawn.length = 0;
      made.draw(everything, { eye: [0, 0, 0] } as unknown as Lighting, ["solid"]);
      return drawn.map(({ copies, room }) => {
        const { texels } = copies as unknown as FakeFloats;
        return [...room.kept.subarray(0, room.count)].map((copy) => texels[copy * 20 + 3]);
      });
    },
    copies: () => drawn.map(({ copies }) => copies),
  };
}

const at = (model: string, number: number, x: number) => footman({ model, number, x });

describe("ModelLayer.replace", () => {
  const trees = [at("Tree.mdl", 1, 10), at("Tree.mdl", 2, 20)];
  const rocks = [at("Rock.mdl", 3, 30)];
  const batchesOf = (things: PlacedThing[], old: Batch[] = []) => thingBatches(things, old);

  it("draws a batch's copies at once where it draws others of its key, and leaves the rest alone", async () => {
    const { layer: models, arrive, draw, asked, copies, deleted } = layer();
    models.replace(batchesOf([...trees, ...rocks]));
    void models.load([0, 0]);
    await arrive("Tree.mdl");
    await arrive("Rock.mdl");
    expect(draw()).toEqual([[10, 20], [30]]);
    const [treeCopies, rockCopies] = copies();

    models.replace(batchesOf([...trees, at("Tree.mdl", 4, 40), ...rocks], models.batches));
    expect(draw()).toEqual([[10, 20, 40], [30]]);
    expect(copies()[1]).toBe(rockCopies);
    expect(deleted).toEqual([treeCopies]);
    expect(asked).toEqual(["Tree.mdl", "Rock.mdl"]);
  });

  it("drops what is gone, and loads only what is new", async () => {
    const { layer: models, arrive, draw, asked } = layer();
    models.replace(batchesOf(trees));
    void models.load([0, 0]);
    await arrive("Tree.mdl");
    models.replace(batchesOf(rocks, models.batches));
    void models.load([0, 0]);
    expect(draw()).toEqual([]);
    await arrive("Rock.mdl");
    expect(draw()).toEqual([[30]]);
    expect(asked).toEqual(["Tree.mdl", "Rock.mdl"]);
  });

  it("draws a model that arrives after an edit where that has put its copies, and none that has gone", async () => {
    const { layer: models, arrive, draw } = layer();
    models.replace(batchesOf([...trees, ...rocks]));
    void models.load([0, 0]);
    models.replace(batchesOf([at("Tree.mdl", 1, 11)], models.batches));
    await arrive("Tree.mdl");
    await arrive("Rock.mdl");
    expect(draw()).toEqual([[11]]);
  });

  it("knows the batches that show nothing, with the things they have by now", async () => {
    const { layer: models, arrive, failed } = layer();
    models.replace(batchesOf([at("Nothing.mdl", 1, 10), ...rocks]));
    void models.load([0, 0]);
    await arrive("Nothing.mdl");
    expect(failed).toHaveBeenCalledTimes(1);
    const now = [at("Nothing.mdl", 1, 10), at("Nothing.mdl", 2, 20)];
    models.replace(batchesOf(now, models.batches));
    expect(models.bare.map(({ things }) => things)).toEqual([now]);
  });

  it("says how far a model reaches over the ground once it has loaded", async () => {
    const { layer: models, arrive } = layer();
    const [batch] = batchesOf(rocks);
    if (!batch) throw new Error("no batch");
    models.replace([batch]);
    void models.load([0, 0]);
    expect(models.groundReachOf(batch.key)).toBeNull();
    await arrive("Rock.mdl");
    expect(models.groundReachOf(batch.key)).toBe(100);
  });
});
