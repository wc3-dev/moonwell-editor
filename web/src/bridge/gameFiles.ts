import type { Scene } from "@wc3-dev/moonwell-editor-bridge";
import { read } from "./bridge.ts";
import type { Use } from "./sharedFiles.ts";

/** How a file of the map or the game is read. */
export type Reading = {
  /** Of a texture only the images that are no longer than this either way. They are there soon, so they come before the rest. */
  side?: number | undefined;
  /** Not before nothing else is waited for. */
  later?: boolean | undefined;
  /** Once this is given, it is not read any more. */
  signal?: AbortSignal | undefined;
};

/**
 * What `use` makes of the bytes of a file of the map or the game, by its path, as a graphics mode and a tileset have it, or with
 * `exact` of the map's file of that very path; null for no such file. The bytes are gone once `use` returns.
 */
export function readGameFile<T>(
  path: string,
  { mode, tileset, exact }: Pick<Scene, "mode"> & { tileset: string | null; exact?: boolean },
  use: Use<T>,
  { side, later, signal }: Reading = {},
): Promise<T | null> {
  const turn = later ? "later" : side ? "first" : undefined;
  const args = { path, mode, tileset, side: side ?? null, ...(exact && { exact }) };
  return read("assets", "file", args, use, { signal, turn });
}
