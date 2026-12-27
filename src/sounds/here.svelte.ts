import type { SoundView, TriggerUses } from "../bridge/index.ts";

/** Which files the stage shows. */
export type Source = "sounds" | "music" | "imported";

/** What is asked before sounds are deleted that triggers use. */
export type Deleting = { sounds: SoundView[]; uses: TriggerUses };

/** What the page keeps of one map while it is open. */
export class Here {
  /** The map's sounds chosen, by their numbers. Either these or files are: there is one selection. */
  numbers = $state.raw<number[]>([]);
  /** The files chosen on the stage, by their paths. */
  paths = $state.raw<string[]>([]);
  /** What the arrow keys and a click with Shift go on from. */
  last = $state.raw<number | string | null>(null);
  /** The file that the stage is to show. */
  shows = $state.raw("");
  source = $state.raw<Source>("sounds");
  /** What the contents are filtered by, and what the stage is. */
  filter = $state("");
  fileFilter = $state("");
  /** The folders that the user opened or closed, by the source and their path. */
  toggled = $state<Record<string, boolean>>({});
  /** The number of the sound that is renamed in the contents; null for none. */
  renaming = $state.raw<number | null>(null);
  deleting = $state.raw<Deleting | null>(null);

  /** Lets go of what goes by the number of a sound. */
  forgetNumbers(): void {
    this.numbers = [];
    if (typeof this.last === "number") this.last = null;
    this.renaming = null;
    this.deleting = null;
  }
}
