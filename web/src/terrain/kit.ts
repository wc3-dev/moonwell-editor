import type { PlacedThing, ThingKind } from "../bridge/index.ts";
import type { MapView, Mark } from "../mapView/index.ts";
import type { Chosen, Held, Some } from "./chosen.svelte.ts";
import type { Clip } from "./clip.svelte.ts";
import type { DrawnMap } from "./drawnMap.svelte.ts";
import type { Gizmo } from "./hands/gizmo.svelte.ts";
import type { MarkActions } from "./markActions.ts";
import type { Mouse } from "./mouse.svelte.ts";
import type { Room } from "./room.ts";
import type { ToolGroup, Tools } from "./tools.svelte.ts";

/** What everything that works on the map shares. */
export type Kit = {
  readonly view: MapView;
  readonly drawn: DrawnMap;
  readonly tools: Tools;
  readonly chosen: Chosen;
  /** The things chosen as the last drag leaves them, also before the map has them there: another one goes on from that. */
  readonly coming: Some;
  readonly clip: Clip;
  readonly mouse: Pick<Mouse, "at" | "ground" | "surface" | "over" | "drag" | "landing" | "shows">;
  readonly gizmo: Pick<Gizmo, "press">;
  readonly marks: Pick<MarkActions, "move">;
  /** Where there is room on the map. */
  readonly room: Room;
  /** The numbers of the things that the user has hidden. They are on the map all the same. */
  hidden: ReadonlySet<number>;
  /** Whether a thing shows: it is of a kind that does, and not hidden. */
  shows(thing: PlacedThing): boolean;
  /** Goes up when the map looks another way from above, as when more of its models have loaded. */
  readonly pictures: number;
  /** The ground at the view's corners, another list each time the camera moves or the view gets another size. */
  readonly seen: readonly (readonly [x: number, y: number])[];
  /** Has kinds of things show again that were hidden, as something of them was picked or has come to the map. */
  showKinds(kinds: readonly ThingKind[]): void;
  /** The same for the regions or the cameras. */
  showMarks(kind: Mark["kind"]): void;
  /** Puts the tools of a group in the user's hand; none for null. */
  use(group: ToolGroup): void;
  /**
   * Makes an edit of what is chosen now, once the edits before it are made and drawn: a page goes by what it has of the map. By then
   * a copy can have taken the place of what was chosen (`Held`). Nothing comes of it once another map is open.
   */
  inTurn<Done>(edit: (held: Held) => Promise<Done>): Promise<Done | undefined>;
  /** Sends an edit and gives the core's answer. A refusal is shown in the status bar, and then there is none. */
  send<Answer>(edit: () => Promise<Answer>): Promise<Answer | undefined>;
  /** Sends an edit and waits until the view has it. Gives whether the core took it. */
  edit(edit: () => Promise<unknown>): Promise<boolean>;
};
