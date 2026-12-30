import type { TreeEntry } from "../bridge/index.ts";

/** An object of a list for a test, which gives only what it cares about. */
export function entryOf(id: string, name = id, given: Partial<TreeEntry> = {}): TreeEntry {
  return {
    id,
    baseId: null,
    name,
    suffix: "",
    path: given.baseId ? ["Custom"] : [],
    changed: false,
    icon: "",
    iconModes: null,
    hidden: false,
    ...given,
  };
}
