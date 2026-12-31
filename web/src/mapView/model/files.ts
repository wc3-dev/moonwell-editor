/** Which files a layer's textures are read from: those its model names, or those the game fills in. */
import type { LayerTexture, ModelLayer } from "./layers.ts";

/** What the game fills a model's replaceable textures with, and whether the model is a cliff or ramp. */
export type Filling = { texture: string | null; cliff: boolean };

/** The replaceable textures the game fills in by what is placed: 11 a cliff's, 31 to 37 a tree's. */
const isFilled = (texture: string | number) =>
  texture === 11 || (Number(texture) >= 31 && Number(texture) <= 37);

/**
 * The files to try, in order, for a layer's texture: a file the model names as it is; for the replaceable textures
 * the game fills in, what is placed says which, and before it, for an HD layer, its
 * `_diffuse` version (an HD tree's diffuse map is LordaeronSnowTree_diffuse, 2048 by 1024, where the Classic texture
 * is 256 by 256 and laid out for the Classic model; seen in the install 2026-10-29). None for any other number.
 *
 * A cliff or ramp has its cliff type's texture whatever its model names (seen in 3.0.1): HD's cliffs name a file the
 * install does not have, Cliff1_Diffuse.tif, and its city ramps Textures\white.blp. The core gives one below
 * ReplaceableTextures\Cliff only when the map has that very file, which is then the one to read: the install has a
 * `_diffuse` there too, for old ramps.
 */
export function texturePaths(
  texture: LayerTexture["name"],
  filling: Filling,
  hd: boolean,
): string[] {
  const own = filling.cliff && filling.texture;
  if (typeof texture === "string" && !own) return texture ? [texture] : [];
  if ((!own && !isFilled(texture)) || !filling.texture) return [];
  // A destructable's texture field names its texture without the extension.
  const extension = /\.[a-z0-9]+$/i.exec(filling.texture)?.[0] ?? "";
  const stem = extension ? filling.texture.slice(0, -extension.length) : filling.texture;
  const file = `${stem}${extension || ".blp"}`;
  const isMaps = filling.cliff && /^ReplaceableTextures\\Cliff\\/i.test(file);
  return hd && !isMaps ? [`${stem}_diffuse${extension || ".blp"}`, file] : [file];
}

/**
 * The files to try for an HD layer's normal map or ORM texture (roughness green, metal blue, team colour alpha): the one
 * the model names, or, where the game fills in the texture (see `texturePaths`), the one beside that.
 */
export function mapPaths(
  { texture, hd }: Pick<ModelLayer, "texture" | "hd">,
  filling: Filling,
  map: "normal" | "orm",
): string[] {
  if (!hd) return [];
  const named = hd[map]?.name;
  const [first] = texturePaths(texture.name, filling, true);
  if (!first || first === texture.name) return typeof named === "string" ? [named] : [];
  // A map's own cliff that is no HD texture has none beside it. World Editor lights it oddly then, in grey facets.
  const beside = first.replace(/(_diffuse)+(\.[a-z0-9]+)$/i, `_${map}$2`);
  return beside === first ? [] : [beside];
}
