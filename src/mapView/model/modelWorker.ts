/** Reads the files of models apart from the page (modelReader.ts), a model at a time. */
import type { GraphicsMode } from "../../bridge/index.ts";
import { type MapModel, modelOf, type Pose } from "./model.ts";

/** A model to read: a file, and the pose it is drawn in. */
export type ModelAsk = {
  number: number;
  bytes: Uint8Array<ArrayBuffer>;
  pose: Pose;
  mode: GraphicsMode;
};

/** What is drawn of it; null for one that cannot be read. */
export type ModelAnswer = { number: number; model: MapModel | null };

// What takes up nearly all the room of a model. It is handed over, not copied.
function buffersOf({ geosets, animation }: MapModel): ArrayBuffer[] {
  const lists = geosets.flatMap(
    ({ positions, normals, tangents, coordinates, indices, bones, weights }) => [
      positions,
      normals,
      ...(tangents ? [tangents] : []),
      ...coordinates,
      indices,
      bones,
      weights,
    ],
  );
  const all = [...lists, animation.poses, animation.values];
  return [...new Set(all.map(({ buffer }) => buffer as ArrayBuffer))];
}

addEventListener("message", ({ data }: MessageEvent<ModelAsk>) => {
  const { number, bytes, pose, mode } = data;
  try {
    const model = modelOf(bytes, pose, mode);
    const transfer = model ? buffersOf(model) : [];
    postMessage({ number, model } satisfies ModelAnswer, { transfer });
  } catch {
    // The page waits for an answer to each.
    postMessage({ number, model: null } satisfies ModelAnswer);
  }
});
