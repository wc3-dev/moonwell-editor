import type { MapView } from "../mapView/index.ts";
import type { Chosen } from "./chosen.svelte.ts";
import type { Clip } from "./clip.svelte.ts";
import type { DrawnMap } from "./drawnMap.svelte.ts";
import type { Mouse } from "./mouse.svelte.ts";
import type { Tools } from "./tools.svelte.ts";

/** What everything that works on the map shares. */
export type Kit = {
  readonly view: MapView;
  readonly drawn: DrawnMap;
  readonly tools: Tools;
  readonly chosen: Chosen;
  readonly clip: Clip;
  readonly mouse: Pick<Mouse, "ground" | "over">;
  /** Sends an edit and gives the core's answer. A refusal is shown in the status bar, and then there is none. */
  send<Answer>(edit: () => Promise<Answer>): Promise<Answer | undefined>;
  /** Sends an edit and waits until the view has it. Gives whether the core took it. */
  edit(edit: () => Promise<unknown>): Promise<boolean>;
};
