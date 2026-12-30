import { address, readings } from "../bridge/index.ts";

/** The pictures that a browser shows itself. The core makes one of the game's own. */
const shown = /\.(png|jpe?g|bmp|gif)$/i;

/** The address of an imported picture as it is, by its path in the map: not the one that a graphics mode shows in its place. */
export function pictureAddress(path: string): string {
  const at = { path, exact: true };
  const from = shown.test(path) ? address("assets", "file", at) : address("assets", "icon", at);
  return `${from}&read=${readings()}`;
}
