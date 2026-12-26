/** A model by itself: how it is read, how it stands, and where a camera is to have all of it in view. */
import type { GraphicsMode, Reading, Use } from "../bridge/index.ts";
import type { Lens, View } from "./camera.ts";
import { type Framing, framingOf } from "./model/bounds.ts";
import { type ParsedModel, readModel } from "./model/mdx.ts";
import { type MapModel, mapModel, type Pose } from "./model/model.ts";

/** Which model to show: its file's path, the mode it is drawn in, and what its replaceable texture takes, if anything says. */
export type ShownModel = { path: string; mode: GraphicsMode; texture: string | null };

/** The replaceable textures the game fills in by what a map has, a cliff's and trees', where nothing says: Lordaeron's first. */
const standIns: Record<number, string> = {
  11: "ReplaceableTextures\\Cliff\\Cliff0.blp",
  31: "ReplaceableTextures\\LordaeronTree\\LordaeronSummerTree.blp",
  32: "ReplaceableTextures\\AshenvaleTree\\AshenTree.blp",
  33: "ReplaceableTextures\\BarrensTree\\BarrensTree.blp",
  34: "ReplaceableTextures\\NorthrendTree\\NorthTree.blp",
  35: "ReplaceableTextures\\Mushroom\\MushroomTree.blp",
  36: "ReplaceableTextures\\RuinsTree\\RuinsTree.blp",
  37: "ReplaceableTextures\\OutlandMushroomTree\\MushroomTree.blp",
};

export const lens: Lens = { fieldOfView: Math.PI / 4, near: (distance) => distance / 50 };
/** Where the camera starts: before the model, a little to its left and above. */
export const front = { yaw: -0.7 * Math.PI, pitch: 0.3 };

/** The pose for an animation's number; a model without any just stands. */
const standing: Pose = [];
export const poseOf = (animation: number): Pose => (animation < 0 ? standing : animation);

/** What is drawn of a model in a pose; undefined when its file names what it does not have, such as a bone. */
export function modelIn(file: ParsedModel, pose: Pose, mode: GraphicsMode): MapModel | undefined {
  try {
    return mapModel(file, pose, mode);
  } catch {
    return undefined;
  }
}

/** Reads a file of the map or the game, by its path, as a graphics mode has it. */
export type ReadFile = <T>(
  path: string,
  mode: GraphicsMode,
  use: Use<T>,
  how?: Reading,
) => Promise<T | null>;

/** The model of a file, or why there is none. */
export async function modelFrom(
  read: ReadFile,
  { path, mode }: ShownModel,
  signal?: AbortSignal,
): Promise<ParsedModel | "notFound" | "notLoaded" | "notRead"> {
  const parsed = (bytes: Uint8Array) => {
    try {
      return readModel(bytes);
    } catch {
      return "notRead";
    }
  };
  try {
    return (await read(path, mode, parsed, { signal })) ?? "notFound";
  } catch {
    return "notLoaded";
  }
}

/** What the replaceable texture of a model takes: what it is given, else one of the game's; null when it has none. */
export function filledIn(file: ParsedModel, texture: string | null): string | null {
  const filled = file.Textures.map(({ ReplaceableId }) => standIns[ReplaceableId ?? 0]);
  return texture ?? filled.find((path) => path !== undefined) ?? null;
}

/** What a camera is to have in view of a model in the pose of one of its animations. */
export const framingIn = (file: ParsedModel, model: MapModel, animation: number): Framing =>
  framingOf(model, [file.Sequences[animation], file.Info]);

/** The view of a camera that has all of a model in it. */
export function viewOf({ middle, radius }: Framing, yaw: number, pitch: number, zoom = 1): View {
  const [x, y, z] = middle;
  const distance = (radius / Math.sin(lens.fieldOfView / 2)) * 0.95 * zoom;
  return { x, y, z, distance, yaw, pitch };
}
