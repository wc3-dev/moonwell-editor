/**
 * The layers of a model's materials as the view draws them. A Classic material is textures laid over each other, each with
 * how it blends; an HD one is a single layer of the HD shader with several maps, which the game's files name in the layer
 * (version 1100) or in six layers of one texture each, under a material that names the shader (version 1000: the normal map
 * second, the ORM third, the emissive map fourth).
 */

/** How a layer goes over what is drawn already: war3-model's FilterMode. */
export const blends = {
  /** Covers it. */
  none: 0,
  /** Covers it where its texture is there, and is not drawn elsewhere. */
  key: 1,
  /** Mixes with it by its alpha. */
  blend: 2,
  /** Adds to it; `addAlpha` by its alpha. */
  add: 3,
  addAlpha: 4,
  /** Multiplies it, `modulate2x` twice. */
  modulate: 5,
  modulate2x: 6,
};

/** The replaceable textures whose colour is the player's. */
export const teamColorId = 1;
export const teamGlowId = 2;

/** A texture a layer names: a file's path or the number of one the game fills in, and whether it repeats either way. */
export type LayerTexture = { name: string | number; across: boolean; down: boolean };

/** What an HD layer has besides its diffuse texture; null for a map it does not have. */
export type HdMaps = {
  /** Occlusion, roughness and metal; its alpha marks where the diffuse texture takes the team colour. */
  orm: LayerTexture | null;
  /** The normal map, of two channels. */
  normal: LayerTexture | null;
  /** The light it gives off itself. */
  emissive: LayerTexture | null;
  /** Whether the ORM's occlusion counts, which its geoset's second coordinates read: how much of the light gets there. */
  baked: boolean;
  /** The colour its edges take that turn from the eye, and how far that is the team's; null for none. */
  rim: { color: [number, number, number]; team: number } | null;
};

export type ModelLayer = {
  /** Its texture, the first of a flipbook's. */
  texture: LayerTexture;
  /** One of `blends`. */
  blend: number;
  /** Which of its geoset's sets of texture coordinates it has. */
  coordinates: number;
  unshaded: boolean;
  /** Whether it is drawn seen from behind too. */
  twoSided: boolean;
  unfogged: boolean;
  /** Whether it is drawn over what is before it, and whether what comes after minds it. */
  overAll: boolean;
  noDepth: boolean;
  /** The HD shader's maps; null for a Classic layer. */
  hd: HdMaps | null;
  /** The parsed layer, whose keyed values the animation reads. */
  source: ParsedLayer;
};

/** The parts of a parsed layer the view reads. */
export type ParsedLayer = {
  FilterMode?: number;
  Shading?: number;
  TextureID?: unknown;
  TVertexAnimId?: number | null;
  CoordId?: number;
  Alpha?: unknown;
  EmissiveGain?: unknown;
  FresnelColor?: unknown;
  FresnelOpacity?: unknown;
  FresnelTeamColor?: unknown;
  ShaderTypeId?: number;
  NormalTextureID?: unknown;
  ORMTextureID?: unknown;
  EmissiveTextureID?: unknown;
};

export type ParsedTexture = { Image?: string; ReplaceableId?: number; Flags?: number };

/** The bits of a layer's shading. */
const shading = {
  unshaded: 1,
  twoSided: 16,
  unfogged: 32,
  noDepthTest: 64,
  noDepthSet: 128,
  baked: 1024, // read and seen in 3.0.1
};

/** The first of the values something may be keyed with; undefined when there is none. */
export function firstOf(value: unknown): ArrayLike<number> | undefined {
  if (typeof value === "number") return [value];
  const keys = (value as { Keys?: { Vector: ArrayLike<number> }[] } | null | undefined)?.Keys;
  if (keys) return keys[0]?.Vector;
  const plain = value as ArrayLike<number> | null | undefined;
  return plain && typeof plain === "object" && plain.length > 0 ? plain : undefined;
}

/** A texture of a model by its number; null for one it does not have. */
export function textureAt(textures: readonly ParsedTexture[], index: unknown): LayerTexture | null {
  const texture = textures[firstOf(index)?.[0] ?? -1];
  if (!texture) return null;
  const flags = texture.Flags ?? 0;
  return {
    name: texture.ReplaceableId ? texture.ReplaceableId : (texture.Image ?? ""),
    across: (flags & 1) !== 0,
    down: (flags & 2) !== 0,
  };
}

const isBaked = (layer: ParsedLayer): boolean => ((layer.Shading ?? 0) & shading.baked) !== 0;

// The colour of an HD layer's edges; null for a layer without.
function rimOf(layer: ParsedLayer): HdMaps["rim"] {
  const opacity = layer.FresnelOpacity;
  if (typeof opacity === "number" ? opacity <= 0 : !firstOf(opacity)) return null;
  const color = firstOf(layer.FresnelColor) ?? [1, 1, 1];
  return {
    color: [color[0] ?? 0, color[1] ?? 0, color[2] ?? 0],
    team: firstOf(layer.FresnelTeamColor)?.[0] ?? 0,
  };
}

/** A material's layers, in the order they are drawn, those without a texture left out; `shader` is the one it names, if any. */
export function layersOf(
  layers: readonly ParsedLayer[],
  textures: readonly ParsedTexture[],
  shader = "",
): ModelLayer[] {
  const file = (index: unknown) => {
    const texture = textureAt(textures, index);
    return typeof texture?.name === "string" && texture.name !== "" ? texture : null;
  };
  const read = (source: ParsedLayer, hd: HdMaps | null): ModelLayer[] => {
    const texture = textureAt(textures, source.TextureID);
    const bits = source.Shading ?? 0;
    if (!texture) return [];
    return [
      {
        texture,
        blend: source.FilterMode ?? blends.none,
        coordinates: source.CoordId === 1 ? 1 : 0,
        unshaded: (bits & shading.unshaded) !== 0,
        twoSided: (bits & shading.twoSided) !== 0,
        unfogged: (bits & shading.unfogged) !== 0,
        overAll: (bits & shading.noDepthTest) !== 0,
        noDepth: (bits & shading.noDepthSet) !== 0,
        hd,
        source,
      },
    ];
  };
  const [first] = layers;
  if (first && first.ShaderTypeId !== 1 && layers.length === 6 && /^shader_hd/i.test(shader)) {
    const map = (layer: number) => file(layers[layer]?.TextureID);
    return read(first, {
      normal: map(1),
      orm: map(2),
      emissive: map(3),
      baked: isBaked(first),
      rim: rimOf(first),
    });
  }
  return layers.flatMap((layer) => {
    if (layer.ShaderTypeId !== 1) return read(layer, null);
    return read(layer, {
      normal: file(layer.NormalTextureID),
      orm: file(layer.ORMTextureID),
      emissive: file(layer.EmissiveTextureID),
      baked: isBaked(layer),
      rim: rimOf(layer),
    });
  });
}
