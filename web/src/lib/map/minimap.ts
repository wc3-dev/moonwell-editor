/**
 * The minimap: where the map's points are on a square picture of it, north up and letterboxed, and the picture the game
 * shows, which is cut to the playable area.
 */
import type { MapRect } from "../bridge.gen.ts";

/** How many pixels the game's minimap picture is each way (TerrainEditor.MinimapSize). */
export const minimapSize = 256;

/** Where a point of the map is on a picture of `rect` that is `size` across, from its top left. */
export function onPicture(rect: MapRect, size: number, x: number, y: number): [number, number] {
  const [width, height] = [rect.right - rect.left, rect.top - rect.bottom];
  const scale = size / Math.max(width, height, 1);
  return [
    (x - rect.left) * scale + (size - width * scale) / 2,
    size - (y - rect.bottom) * scale - (size - height * scale) / 2,
  ];
}

/** The point of the map a pixel of such a picture shows, kept to the map. */
export function fromPicture(rect: MapRect, size: number, px: number, py: number): [number, number] {
  const [width, height] = [rect.right - rect.left, rect.top - rect.bottom];
  const scale = size / Math.max(width, height, 1);
  const x = rect.left + (px - (size - width * scale) / 2) / scale;
  const y = rect.bottom + (size - py - (size - height * scale) / 2) / scale;
  return [
    Math.min(Math.max(x, rect.left), rect.right),
    Math.min(Math.max(y, rect.bottom), rect.top),
  ];
}

/** Bytes as base64. */
export function base64Of(bytes: Uint8Array | Uint8ClampedArray): string {
  let text = "";
  const step = 0x8000;
  for (let at = 0; at < bytes.length; at += step) {
    text += String.fromCharCode(...bytes.subarray(at, at + step));
  }
  return btoa(text);
}

/** The game's minimap picture, as base64 pixels: a picture of the whole `map` cut to its playable area. */
export function gamePicture(picture: ImageData, map: MapRect, playable: MapRect): string {
  const canvas = (size: number) => {
    const made = document.createElement("canvas");
    made.width = size;
    made.height = size;
    const context = made.getContext("2d", { willReadFrequently: true });
    if (!context) throw new Error("No 2D canvas.");
    return { made, context };
  };
  const whole = canvas(picture.width);
  whole.context.putImageData(picture, 0, 0);
  const { context } = canvas(minimapSize);
  context.fillRect(0, 0, minimapSize, minimapSize);
  context.imageSmoothingQuality = "high";
  const [l, t] = onPicture(map, picture.width, playable.left, playable.top);
  const [r, b] = onPicture(map, picture.width, playable.right, playable.bottom);
  const [tl, tt] = onPicture(playable, minimapSize, playable.left, playable.top);
  const [tr, tb] = onPicture(playable, minimapSize, playable.right, playable.bottom);
  context.drawImage(whole.made, l, t, r - l, b - t, tl, tt, tr - tl, tb - tt);
  return base64Of(context.getImageData(0, 0, minimapSize, minimapSize).data);
}
