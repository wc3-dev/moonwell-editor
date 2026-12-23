import { mat4 } from "gl-matrix";
import { describe, expect, it, vi } from "vitest";
import { groundRules, type SceneLight } from "../../bridge/index.ts";
import { readTerrain } from "../terrain.ts";
import { footman, terrainBytes } from "../testing.ts";
import { type Decal, DecalLayer, decalCorners, pavingOf, shadowsOf } from "./decals.ts";
import { lighting } from "./lighting.ts";

vi.mock("./program.ts", () => ({ program: () => ({}), floatTexture: () => ({}) }));

/** A map of 4 by 4 tiles, its corner at 0, 0. */
const terrain = () =>
  readTerrain(
    terrainBytes(5, 5, () => 64),
    0,
    0,
  );

const shadow = { texture: "Shadow.blp", x: 50, y: 30, width: 140, height: 120, onWater: true };

describe("shadowsOf and pavingOf", () => {
  it("lay a shadow by its own point and a building's paving by its middle", () => {
    const things = [
      footman({ x: 200, y: 300, shadow }),
      footman({ x: 100, y: 200, under: { texture: "Paving.blp", half: 110 } }),
    ];
    expect(shadowsOf(things)).toEqual([
      { picture: "Shadow.blp", left: 150, bottom: 270, width: 140, height: 120 },
    ]);
    expect(pavingOf(things)).toEqual([
      { picture: "Paving.blp", left: -10, bottom: 90, width: 220, height: 220 },
    ]);
  });
});

describe("decalCorners", () => {
  const decal = (change: Partial<Decal>): Decal => ({
    picture: "a",
    left: 128,
    bottom: 128,
    width: 128,
    height: 128,
    ...change,
  });
  const cornersOf = (corners: Float32Array | undefined) =>
    Array.from({ length: (corners?.length ?? 0) / 4 }, (_, index) =>
      Array.from(corners?.subarray(index * 4, index * 4 + 4) ?? []),
    );

  it("has the two triangles the ground has of a tile, the picture's top its north", () => {
    const [corners] = decalCorners([decal({})], terrain()).values();
    expect(cornersOf(corners)).toEqual([
      [1, 1, 0, 1],
      [2, 1, 1, 1],
      [1, 2, 0, 0],
      [1, 2, 0, 0],
      [2, 1, 1, 1],
      [2, 2, 1, 0],
    ]);
  });

  it("covers every tile a picture touches, however far that lies outside it", () => {
    const [corners] = decalCorners([decal({ left: 100, width: 64 })], terrain()).values();
    const across = cornersOf(corners);
    expect(across).toHaveLength(12);
    expect(across[0]).toEqual([0, 1, -100 / 64, 1]);
  });

  it("leaves out what lies outside the map and under a cliff's model", () => {
    const ground = terrain();
    ground.tiles[0] = 0;
    const [corners] = decalCorners(
      [decal({ left: -200, bottom: -200, width: 400, height: 400 })],
      ground,
    ).values();
    // Of the four tiles in the map's corner one is a cliff's.
    expect(cornersOf(corners)).toHaveLength(18);
  });

  it("has only the tiles with water of those that lie on it", () => {
    const ground = terrain();
    ground.tiles[5] = (ground.tiles[5] ?? 0) | groundRules.wet;
    const [corners] = decalCorners(
      [decal({ left: 100, width: 200, height: 200 })],
      ground,
      groundRules.wet,
    ).values();
    expect(cornersOf(corners).map(([column, row]) => [column, row])).toEqual([
      [1, 1],
      [2, 1],
      [1, 2],
      [1, 2],
      [2, 1],
      [2, 2],
    ]);
  });

  it("groups by picture", () => {
    const groups = decalCorners([decal({}), decal({ picture: "b" }), decal({})], terrain());
    expect([...groups].map(([picture, { length }]) => [picture, length / 24])).toEqual([
      ["a", 2],
      ["b", 1],
    ]);
  });
});

/** A WebGL context that makes an object for every create call and keeps the textures bound and deleted. */
function fakeGl(): { gl: WebGL2RenderingContext; bound: unknown[]; deleted: unknown[] } {
  const bound: unknown[] = [];
  const deleted: unknown[] = [];
  const gl = new Proxy(
    {},
    {
      get: (_, name: string) => {
        if (name === "bindTexture")
          return (_target: unknown, texture: unknown) => bound.push(texture);
        if (name === "deleteTexture") return (texture: unknown) => deleted.push(texture);
        if (name.startsWith("create")) return () => ({});
        return () => null;
      },
    },
  ) as WebGL2RenderingContext;
  return { gl, bound, deleted };
}

const light: SceneLight = { toward: [0, 0, 1], color: [1, 1, 1], ambient: [0, 0, 0], sky: 0 };

describe("DecalLayer", () => {
  const shadows = (...x: number[]) => shadowsOf(x.map((at) => footman({ x: at, y: 200, shadow })));

  it("keeps its pictures when others are laid, after a change to what stands on the map", () => {
    const { gl, bound, deleted } = fakeGl();
    const layer = new DecalLayer(gl, terrain());
    layer.lay(shadows(200));
    const picture = {} as WebGLTexture;
    layer.take(shadow.texture, { picture });
    layer.lay(shadows(400));
    expect(layer.wanted).toEqual([]);
    layer.draw(mat4.create(), lighting(light, false, "terrain"));
    expect(bound).toContain(picture);
    expect(deleted).not.toContain(picture);
  });

  it("wants only the pictures it has not loaded, and drops one that comes twice", () => {
    const { gl, deleted } = fakeGl();
    const layer = new DecalLayer(gl, terrain());
    const flyer = { ...shadow, texture: "Flyer.blp" };
    layer.lay(
      shadowsOf([footman({ x: 200, y: 200, shadow }), footman({ x: 200, y: 200, shadow: flyer })]),
    );
    layer.take(shadow.texture, { picture: {} as WebGLTexture });
    expect(layer.wanted).toEqual(["Flyer.blp"]);
    const second = {} as WebGLTexture;
    layer.take(shadow.texture, { picture: second });
    expect(deleted).toEqual([second]);
  });
});
