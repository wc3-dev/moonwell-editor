import type { CardPlace, FunctionKind, MapInfo, TreeItem, VariableInput } from "../bridge/index.ts";
import type { OpenMenu } from "../controls/index.ts";
import type { View } from "./layout.ts";
import type { Zone } from "./tree.ts";

/** The kinds of function that a trigger has lists of. */
export type ListKind = Exclude<FunctionKind, "call">;

/** The place that the user asked for a function at. The functions it names go by their ids, as others can come before them. */
export type AskedGoal = {
  trigger: number;
  /** The function in whose block it goes; null for the trigger's own list. */
  parent: number | null;
  branch: number;
  /** The function that it takes the place of; null for none. */
  changes: number | null;
};

/** An item that the user asked to delete. */
export type Deleting = {
  item: TreeItem;
  /** The triggers it would take a value away from that the script needs. */
  emptied: string[];
};

/** What the shelf shows: the functions of a kind that a category and the text typed find, and the one chosen. */
class Offer {
  /** Null for events, conditions and actions together. */
  kind = $state<ListKind | null>("action");
  category = $state("");
  text = $state("");
  /** The `functionKey` of the one chosen. */
  chosen = $state("");
}

/** What a function goes by among those of every kind. */
export const functionKey = (kind: FunctionKind, name: string): string => `${kind} ${name}`;

/** A change of a variable that was picked and not sent yet. */
export type AskedChange = {
  id: number;
  change: Partial<VariableInput>;
  /** The triggers it would take a value away from that the script needs; null until the core has said. */
  emptied: string[] | null;
};

/** A change of a variable that is on its way to the core, and whether that refused it. */
export type SentChange = { id: number; change: Partial<VariableInput>; refused: boolean };

/** What the page keeps of the changes of the map's variables. */
export class VariableChanges {
  /** What was sent, in that order, until the map has it: the next change starts from it. */
  sent = $state.raw<readonly SentChange[]>([]);
  asked = $state.raw<AskedChange | null>(null);
  /** Why the core refused the last change, and of which variable. */
  refused = $state.raw<{ id: number; why: string } | null>(null);
}

/** What the page keeps of one map while it is open. It has no `$derived`, which would end with the page that read it first. */
export class Here {
  /** The item selected and the category it is in, which stays when the item goes; null until one is. */
  selected = $state.raw<{ id: number; category: number | null } | null>(null);
  /** Where the user is. The one selection shows strong there and faint on the other side. */
  zone = $state.raw<Zone>("tree");
  /** Whether the trigger selected has the whole stage. */
  full = $state(false);
  /** What the tree is filtered by. */
  filter = $state("");
  /** The categories the user opened or closed. The others are as World Editor has them. */
  toggled = $state<Record<number, boolean>>({});
  /** The triggers whose comment has a box though there is none yet. */
  commenting = $state<Record<number, boolean>>({});
  /** The blocks of functions the user closed, each by the function's id and its own number: `12 1`. */
  closed = $state<Record<string, boolean>>({});
  readonly offer = new Offer();
  readonly variables = new VariableChanges();
  /** Where the user asked for a function; null for at the end of the trigger selected. */
  goal = $state.raw<AskedGoal | null>(null);
  /** The parameter that is open: the function on the card, by its id, and the path from there. Null for none. */
  parameter = $state.raw<{ trigger: number; function: number; path: string } | null>(null);
  /** The item it asks whether to delete. */
  deleting = $state.raw<Deleting | null>(null);
  menu = $state.raw<OpenMenu | null>(null);
  /** The item whose name is in a box to change, in its row or on its card, which clicking away does not change. */
  renaming = $state.raw<{ id: number; zone: Zone } | null>(null);
  /** The kind of the function copied last, which the core keeps with the map. */
  copied = $state.raw<{ map: MapInfo; kind: FunctionKind } | null>(null);
  /** Cards that were moved or folded, until the core's answer has them so. */
  moved = $state.raw<Map<number, CardPlace> | null>(null);
  /** A card the grid is to bring into view. */
  flyTo = $state.raw<number | null>(null);
  /** The id of a function that the grid is to bring into view on its card. */
  reveals = $state.raw<number | null>(null);
  /** How the grid of each category was left. */
  readonly views = new Map<number, { view: View; columns: number }>();
}
