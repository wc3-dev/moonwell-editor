import { describe, expect, it } from "vitest";
import { blends, layersOf, type ParsedLayer, type ParsedTexture, textureAt } from "./layers.ts";

const textures: ParsedTexture[] = [
  { Image: "Troll_diffuse.dds", Flags: 3 },
  { Image: "Troll_normal.dds" },
  { Image: "Troll_orm.dds" },
  { Image: "Troll_emissive.dds" },
  { ReplaceableId: 1 },
  { Image: "Cape.blp", Flags: 1 },
];

describe("textureAt", () => {
  it("gives a file's path or a replaceable texture's number, and which way it repeats", () => {
    expect(textureAt(textures, 0)).toEqual({ name: "Troll_diffuse.dds", across: true, down: true });
    expect(textureAt(textures, 5)).toEqual({ name: "Cape.blp", across: true, down: false });
    expect(textureAt(textures, 4)).toEqual({ name: 1, across: false, down: false });
    expect(textureAt(textures, 9)).toBeNull();
  });

  it("gives the first of a flipbook's", () => {
    const pages = {
      Keys: [
        { Frame: 0, Vector: [5] },
        { Frame: 40, Vector: [0] },
      ],
    };
    expect(textureAt(textures, pages)?.name).toBe("Cape.blp");
  });
});

describe("layersOf", () => {
  it("keeps a Classic material's layers in order, each with how it blends and is lit", () => {
    const [team, skin, glow] = layersOf(
      [
        { FilterMode: 0, TextureID: 4 },
        { FilterMode: 2, TextureID: 0, Shading: 16, CoordId: 1 },
        { FilterMode: 3, TextureID: 5, Shading: 1 | 32 | 64 | 128 },
      ],
      textures,
    );
    expect(team).toMatchObject({ texture: { name: 1 }, blend: blends.none, hd: null });
    expect(skin).toMatchObject({ blend: blends.blend, twoSided: true, coordinates: 1 });
    expect(skin).toMatchObject({
      unshaded: false,
      unfogged: false,
      overAll: false,
      noDepth: false,
    });
    expect(glow).toMatchObject({ blend: blends.add, unshaded: true, unfogged: true });
    expect(glow).toMatchObject({ overAll: true, noDepth: true, twoSided: false });
  });

  it("leaves out a layer without a texture", () => {
    expect(layersOf([{ FilterMode: 0, TextureID: 9 }], textures)).toEqual([]);
  });

  it("reads an HD layer's maps, named in it or, in older files, in six layers of one each", () => {
    const newer: ParsedLayer = {
      FilterMode: 1,
      TextureID: 0,
      NormalTextureID: 1,
      ORMTextureID: 2,
      EmissiveTextureID: 3,
      ShaderTypeId: 1,
    };
    const older = [0, 1, 2, 3, 4, 0].map((id) => ({ FilterMode: 0, TextureID: id }));
    for (const [layers, blend] of [
      [[newer], 1],
      [older, 0],
    ] as const) {
      const read = layersOf(layers, textures, "Shader_HD_DefaultUnit");
      expect(read).toHaveLength(1);
      expect(read[0]).toMatchObject({
        texture: { name: "Troll_diffuse.dds" },
        blend,
        hd: {
          normal: { name: "Troll_normal.dds" },
          orm: { name: "Troll_orm.dds" },
          emissive: { name: "Troll_emissive.dds" },
          rim: null,
        },
      });
    }
  });

  it("keeps the six layers of a Classic material", () => {
    const six = [0, 1, 2, 3, 4, 0].map((id) => ({ FilterMode: 0, TextureID: id }));
    expect(layersOf(six, textures)).toHaveLength(6);
    expect(layersOf(six, textures, "Shader_SD_FixedFunction")).toHaveLength(6);
  });

  it("knows an HD layer with its shade baked in by a bit of its shading", () => {
    const [plain, baked] = [0, 1024].map(
      (Shading) =>
        layersOf([{ TextureID: 0, ORMTextureID: 2, ShaderTypeId: 1, Shading }], textures)[0],
    );
    expect(plain?.hd?.baked).toBe(false);
    expect(baked?.hd?.baked).toBe(true);
  });

  it("reads the colour of an HD layer's edges, where they have any", () => {
    const edged = (FresnelOpacity: unknown) =>
      layersOf(
        [
          {
            TextureID: 0,
            ShaderTypeId: 1,
            FresnelOpacity,
            FresnelColor: [1, 0.5, 0],
            FresnelTeamColor: 1,
          },
        ],
        textures,
      )[0]?.hd?.rim;
    expect(edged(0.3)).toEqual({ color: [1, 0.5, 0], team: 1 });
    expect(edged(0)).toBeNull();
    expect(edged(undefined)).toBeNull();
    expect(edged({ Keys: [{ Frame: 0, Vector: [0.5] }] })).toEqual({ color: [1, 0.5, 0], team: 1 });
  });
});
