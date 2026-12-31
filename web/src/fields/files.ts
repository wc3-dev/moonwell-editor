/** The icons and models to pick from, the game's (mdlsvensson, 2026-10-27) and the map's own, and which a field is likely to want. */
import type { AssetKind, FieldView, GraphicsMode, ImportedFile, Kind } from "../bridge/index.ts";

/** What there is a list of files for. */
export type Pickable = AssetKind | "music";

/**
 * The paths that hold every word of a text, whichever slash it is typed with, best first: those with all of them in the file's
 * name before those that hold one only in their folders, then by `order`, then as they came. None is left out for the order
 * (mdlsvensson, 2026-10-27: any model for any field of models).
 */
export function searchPaths(
  paths: readonly string[],
  text: string,
  most: number,
  order: (path: string) => number,
): string[] {
  const words = text.toLowerCase().replaceAll("/", "\\").split(/\s+/).filter(Boolean);
  const holds = (text: string) => words.every((word) => text.includes(word));
  return paths
    .map((path) => ({ path, lower: path.toLowerCase() }))
    .filter(({ lower }) => holds(lower))
    .map(({ path, lower }) => {
      const inName = holds(lower.slice(lower.lastIndexOf("\\") + 1));
      return { path, rank: inName ? 0 : 1, order: order(path) };
    })
    .sort((a, b) => a.rank - b.rank || compare(a.order, b.order))
    .slice(0, most)
    .map(({ path }) => path);
}

/**
 * The same for all the ways to write a path: in either letter case, with either slash, `.mdl` for `.mdx`, and `.dds`, `.tga` or
 * `.tif` for `.blp`, by which the game finds them too (FilePaths.cs).
 */
export const pathKey = (path: string): string =>
  path
    .trim()
    .toLowerCase()
    .replaceAll("/", "\\")
    .replace(/\.mdx$/, ".mdl")
    .replace(/\.(dds|tga|tif)$/, ".blp");

/** The same for a path that a field of some kind of file has: the game's data write most models without an extension. */
export const valueKey = (path: string, kind: Pickable): string => {
  const key = pathKey(path);
  return kind === "model" && key !== "" && !key.endsWith(".mdl") ? `${key}.mdl` : key;
};

/** The fields with the model of a doodad's and a destructable's variations, and those with how many there are. */
const variations: Record<string, string> = { dfil: "dvar", bfil: "bvar" };

/** The file of a model, and the one that shows where the graphics mode does not have that; "" for none. */
export type ModelFile = { path: string; instead: string };

/**
 * The file of a model that a field names. A kind with several variations has a file for each, with its number before the
 * extension, and the field names none of them: the first is given. Where the mode does not have it, all variations are the one
 * without a number, as on the map (`TypeLooks.ModelOf` in the core).
 */
export function modelFile(path: string, field: FieldView, fields: readonly FieldView[]): ModelFile {
  if (!hasVariations(field, fields)) return { path, instead: "" };
  return { path: path.replace(/(\.md[lx])?$/i, "0$1"), instead: path };
}

/** Whether a field names the model of several variations, each of which has a file of its own. */
export const hasVariations = ({ id }: FieldView, fields: readonly FieldView[]): boolean =>
  Number(fields.find((field) => field.id === variations[id])?.value) > 1;

/**
 * How such a field names each of some models: those with a number before the extension, from 0 on, are the variations of one, which
 * is named without number and extension, as the game's data do. The others keep their paths.
 */
export function asVariations(paths: readonly string[]): (path: string) => string {
  const partsOf = (path: string) => /^(.*?)(0|[1-9]\d*)\.md[lx]$/i.exec(path);
  const stems = new Set<string>();
  // The shorter first: of `Tree0` to `Tree10` the last is no first one of `Tree1`.
  const firsts = paths.filter((path) => /0\.md[lx]$/i.test(path));
  for (const path of firsts.toSorted((one, other) => one.length - other.length)) {
    const stem = path.replace(/0\.md[lx]$/i, "");
    if (!stemOf(path)) stems.add(pathKey(stem));
  }

  /** What is before the number of a variation; "" for a model that is none. */
  function stemOf(path: string): string {
    const [, before = "", number = ""] = partsOf(path) ?? [];
    // Digits before the last ones can be the name's own, as in `Tree2` with `Tree20`.
    for (let at = 0; at < number.length; at++) {
      const isNumber = number[at] !== "0" || at === number.length - 1;
      const stem = before + number.slice(0, at);
      if (isNumber && stems.has(pathKey(stem))) return stem;
    }
    return "";
  }

  return (path) => {
    const alone = path.replace(/\.md[lx]$/i, "");
    return stemOf(path) || (stems.has(pathKey(alone)) ? alone : path);
  };
}

/** The button of a command, by its file's name as the game's are called. The game finds one that is off by the one that is on. */
const isButton = (path: string) => /(^|\\)(btn|pasbtn|atc|upg)[^\\]*$/i.test(path);
const isOff = (path: string) => /(^|\\)dis(btn|pasbtn|atc|upg)[^\\]*$/i.test(path);

/**
 * The map's own files that a field can name in a graphics mode, by the paths it names them by. Any picture can be an icon. Left
 * out are those that the game finds by another's name: a model's portrait, and an icon that is off.
 */
export function mapPaths(
  files: readonly ImportedFile[],
  kind: Pickable,
  mode: GraphicsMode,
): string[] {
  const wanted = { model: "model", music: "sound", icon: "picture", texture: "picture" }[kind];
  const paths = new Map<string, string>();
  for (const { name, size, ...file } of files) {
    if (file.kind !== wanted || size === null || file.teen || file.locale) continue;
    if (file.mode !== "any" && file.mode !== mode) continue;
    if (kind === "model" ? /_portrait\.md[lx]$/i.test(name) : kind === "icon" && isOff(name))
      continue;
    const key = pathKey(name);
    if (!paths.has(key)) paths.set(key, name);
  }
  return [...paths.values()];
}

/** The map's pictures that are called as an icon is first: the others are most often textures of its models. */
export const buttonsFirst = (path: string): number => (isButton(path) ? 0 : 1);

// Two that are not in the order are both at infinity, whose difference is no number.
const compare = (a: number, b: number) => (a === b ? 0 : a - b);

/** Paths in a list first, in its order. */
export function byList(paths: readonly string[]): (path: string) => number {
  const places = new Map<string, number>();
  for (const [at, path] of paths.entries()) {
    const key = pathKey(path);
    if (!places.has(key)) places.set(key, at);
  }
  return (path) => places.get(pathKey(path)) ?? Number.POSITIVE_INFINITY;
}

const missiles = ["ua1m", "ua2m", "amat", "fmat"];
const spells = ["Abilities\\Spells\\", "Abilities\\"];
const doodads = ["Doodads\\", "Objects\\"];
const folders: Record<Kind, string[]> = {
  unit: ["Units\\"],
  item: ["Objects\\InventoryItems\\"],
  destructable: doodads,
  doodad: doodads,
  ability: spells,
  buff: spells,
  upgrade: spells,
};

/** The folders with the models a field of a kind of object is likely to have. */
function foldersFor(kind: Kind, { id }: FieldView): string[] {
  if (missiles.includes(id)) return ["Abilities\\Weapons\\"];
  return id === "uspa" ? ["Objects\\Spawnmodels\\", ...folders[kind]] : folders[kind];
}

/** The models a field is likely to have first. */
export function modelsFor(kind: Kind, field: FieldView): (path: string) => number {
  const likely = foldersFor(kind, field).map((folder) => folder.toLowerCase());
  return (path) => {
    const at = likely.findIndex((folder) => path.toLowerCase().startsWith(folder));
    return at < 0 ? Number.POSITIVE_INFINITY : at;
  };
}
