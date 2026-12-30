import type { Files } from "./modelStore.ts";
import { isDropped, isShort } from "./textures.ts";

/**
 * Makes a texture of a file, or puts the whole of the file into the one that it was made of when its largest images were still to
 * come.
 */
export type Make = (bytes: Uint8Array, texture?: WebGLTexture) => WebGLTexture | null;

/**
 * How long the sides of the images are at most that a texture shows with at first. A map in Definitive Edition has 2,000 of
 * them: with those of 512 it took half as long again until all of it was there (measured 2026-12-26).
 */
const firstSide = 256;

/**
 * Loads a texture: null when there is no such file, or it cannot be read. A large one is there with its smaller images first,
 * and gets the others once nothing else is waited for.
 * @param sharper Is told once it has them.
 */
export async function loadTexture(
  { read }: Pick<Files, "read">,
  path: string,
  make: Make,
  sharper: () => void,
  side = firstSide,
): Promise<WebGLTexture | null> {
  let short = false;
  const use = (bytes: Uint8Array) => {
    short = isShort(bytes);
    return make(bytes);
  };
  const made = await read(path, use, { side }).catch(() => null);
  if (made && short) {
    const rest = (bytes: Uint8Array) => (isDropped(made) ? null : make(bytes, made));
    read(path, rest, { later: true }).then(
      (whole) => whole && sharper(),
      () => {},
    );
  }
  return made;
}
