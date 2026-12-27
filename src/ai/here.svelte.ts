import type { AiEntryView, AiRace } from "../bridge/index.ts";
import type { OpenMenu } from "../controls/index.ts";
import type { Section } from "./texts.ts";

/** What the page keeps of one map while it is open. It has no `$derived`, which would end with the page that read it first. */
export class Here {
  /** The AI that is picked, by its id; null until one is. */
  ai = $state.raw<string | null>(null);
  section = $state.raw<Section>("general");
  /** The group that is opened, by its number; null for the list of them. */
  group = $state.raw<number | null>(null);
  /** The places of the lines selected, in order. */
  lines = $state.raw<readonly number[]>([]);
  /** The line that Shift selects from, and the arrows go from. */
  at = $state(0);
  /** The parameter that is open of the condition of the line selected, by its path from the condition's own; null for none. */
  parameter = $state.raw<string | null>(null);
  /** Whether it asks before it deletes the conditions selected, which lines have. */
  deleting = $state(false);
  /** What was typed to find something to add. */
  finds = $state("");
  /** The race it asks whether to change to. */
  race = $state.raw<AiRace | null>(null);
  /** The AI it asks whether to close without its changes. */
  closing = $state.raw<AiEntryView | null>(null);
  /** The AI that goes into the map, where another file has its path: it asks whether to replace that. */
  adding = $state.raw<AiEntryView | null>(null);
  /** The AI it asks whether to take from the map, as something starts its script; and what does. */
  removing = $state.raw<{ entry: AiEntryView; starters: string[] } | null>(null);
  /** The group whose name is typed in the contents, by its number. */
  renaming = $state.raw<number | null>(null);
  menu = $state.raw<OpenMenu | null>(null);
}
