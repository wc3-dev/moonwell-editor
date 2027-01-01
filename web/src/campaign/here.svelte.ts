import type { LeftImport } from "../bridge/index.ts";

/** What is chosen: a button by its place, or a map by its name. There is one selection. */
export type Chosen = { button: number } | { map: string };

/** What the page asks the user, or has to say. */
export type Question =
  /** For a path, where the core has no window to ask in. */
  | { about: "path"; title: string; action: string; answer: (path: string | null) => void }
  /** Whether to take a map out that buttons open. */
  | { about: "remove"; map: string; buttons: number }
  /** Which maps were not added, and why. */
  | { about: "left"; left: readonly LeftImport[] };

/** What the page keeps of one campaign while it is open. */
export class Here {
  chosen = $state.raw<Chosen | null>(null);
  /** The map that gets another name in the contents; null for none. */
  renaming = $state.raw<string | null>(null);
  question = $state.raw<Question | null>(null);
}
