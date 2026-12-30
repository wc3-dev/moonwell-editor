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
  /** The sound that got another name last, and what the contents were filtered by then: that finds it still while it is chosen. */
  renamed = $state.raw<{ number: number; filter: string } | null>(null);
  deleting = $state.raw<Deleting | null>(null);

  /** What the user has chosen and what shows: another text once they have gone on to anything else. */
  get moment(): string {
    const { numbers, paths, source, filter, fileFilter } = this;
    return JSON.stringify([numbers, paths, source, filter, fileFilter]);
  }

  /** Lets go of what goes by the number of a sound. */
  forgetNumbers(): void {
    this.numbers = [];
    if (typeof this.last === "number") this.last = null;
    this.renaming = null;
    this.renamed = null;
    this.deleting = null;
  }
}
