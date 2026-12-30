import { type MapRect, toolRules } from "../bridge/index.ts";
import { onPicture } from "../mapView/index.ts";

/**
 * The pixels of the picture that the game shows as a map's minimap, from one of the whole map: only the playable area, north
 * up, in the middle of a black square.
 */
export function gamePicture(whole: ImageData, map: MapRect, playable: MapRect): Uint8Array {
  const size = toolRules.minimapSize;
  const from = context(whole.width);
  from.putImageData(whole, 0, 0);
  const to = context(size);
  to.fillRect(0, 0, size, size);
  to.imageSmoothingQuality = "high";
  const [left, top] = onPicture(map, whole.width, playable.left, playable.top);
  const [right, bottom] = onPicture(map, whole.width, playable.right, playable.bottom);
  const [x, y] = onPicture(playable, size, playable.left, playable.top);
  const width = size - 2 * x;
  const height = size - 2 * y;
  to.drawImage(from.canvas, left, top, right - left, bottom - top, x, y, width, height);
  return new Uint8Array(to.getImageData(0, 0, size, size).data.buffer);
}

function context(size: number): CanvasRenderingContext2D {
  const canvas = document.createElement("canvas");
  canvas.width = size;
  canvas.height = size;
  const made = canvas.getContext("2d", { willReadFrequently: true });
  if (!made) throw new Error("There is no 2D canvas.");
  return made;
}
