import { beforeEach, describe, expect, it, vi } from "vitest";
import type { Use } from "../../bridge/index.ts";
import type { DecalLayer } from "./decals.ts";
import type { GroundLayer } from "./ground.ts";
import { LayerTextures } from "./layerTextures.ts";

vi.mock("./textures.ts", async (original) => ({
  ...(await original<object>()),
  makeTexture: () => ({}),
  makeGroundTexture: () => ({}),
}));

/** Files that come when the test says so. */
let waiting: { path: string; come: () => void }[];
let deleted: unknown[];
let textures: LayerTextures;
const read = async <T>(path: string, use: Use<T>): Promise<T | null> => {
  await new Promise<void>((come) => waiting.push({ path, come }));
  return use(new Uint8Array(4));
};
const come = async (count: number) => {
  for (const each of waiting.splice(0, count)) each.come();
  await new Promise((resolve) => setTimeout(resolve, 5));
};
const paths = () => waiting.map(({ path }) => path);

beforeEach(() => {
  waiting = [];
  deleted = [];
  const gl = { deleteTexture: (texture: unknown) => deleted.push(texture) };
  textures = new LayerTextures(
    gl as unknown as WebGL2RenderingContext,
    { read, redraw: () => {} },
    true,
  );
});

/** The pictures on the ground, of which one is wanted until it is there. */
function decals() {
  const taken: string[] = [];
  const layer = {
    get wanted() {
      return taken.length > 0 ? [] : ["Paving_diffuse.dds"];
    },
    take: (path: string) => taken.push(path),
  };
  return { layer: layer as unknown as DecalLayer, taken };
}

describe("the textures of the layers", () => {
  it("are asked for once, however often the map changes while they are on their way", async () => {
    const { layer, taken } = decals();
    const all = [...textures.ofDecals(layer), ...textures.ofDecals(layer)];
    const asked = paths();
    expect(new Set(asked).size).toBe(asked.length);
    await come(asked.length);
    await Promise.all(all);
    expect(taken).toEqual(["Paving_diffuse.dds"]);

    const set: string[] = [];
    const ground = {
      wanted: ["Dirt_diffuse.dds"],
      lacks: (_: string, kind: string) => !set.includes(kind),
      setSheet: (_path: string, _sheet: unknown, kind: string) => set.push(kind),
    } as unknown as GroundLayer;
    void textures.ofGround(ground);
    void textures.ofGround(ground);
    expect(new Set(paths()).size).toBe(paths().length);
    // Of one with a part there already, only the others are.
    const parts = paths().length;
    await come(1);
    void textures.ofGround(ground);
    expect(paths()).toHaveLength(parts - 1);
    await come(parts);
    expect(set).toHaveLength(parts);
  });

  it("are freed when what draws is gone before they are there", async () => {
    const { layer, taken } = decals();
    const all = textures.ofDecals(layer);
    const parts = waiting.length;
    expect(parts).toBeGreaterThan(1);
    await come(1);
    textures.stop();
    await come(parts);
    await Promise.all(all);
    // The one that was there is freed, and of the others none is made.
    expect([taken, deleted.length]).toEqual([[], 1]);
  });
});
