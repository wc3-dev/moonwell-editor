import type { FileUse } from "../bridge/index.ts";

/** Each place once that names files: several files can be named by the same one. */
export function onceEach(uses: readonly FileUse[]): FileUse[] {
  const seen = new Map(
    uses.map((use) => [[use.user, use.kind, use.id, use.name, use.field].join("|"), use]),
  );
  return [...seen.values()];
}
