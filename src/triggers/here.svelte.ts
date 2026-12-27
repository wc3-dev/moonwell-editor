import type {
  CardPlace,
  Choice,
  FunctionKind,
  MapInfo,
  TreeItem,
  VariableInput,
} from "../bridge/index.ts";
import type { OpenMenu } from "../controls/index.ts";
import type { KeptColumns, View } from "./layout.ts";
import type { Zone } from "./tree.ts";

/** The kinds of function that a trigger has lists of. */
export type ListKind = Exclude<FunctionKind, "call">;

/** Where a line is written. The functions it names go by their ids, as others can come before them. */
export type WritingPlace = {
  trigger: number;
  /** The list it stands in. */
  kind: ListKind;
  /** Whether it can be an event, a condition or an action, each of which goes last in the list of its kind. */
  any: boolean;
  /** The function in whose block it is; null for the trigger's own list. */
  parent: number | null;
  branch: number;
  /** The function that it is under; null for the end of the list. */
  after: number | null;
  /** The function that the box stands in place of; null for none. */
  on: number | null;
  /** Whether that is changed for another function. Else what is typed changes its values, or is a new line under it. */
  replaces: boolean;
};

/** A line that the user writes: a new function, or a change of one. */
export class Writing {
  text = $state("");
  /** The things on the map that it names, by their names in the script, as the user clicked them. */
  pointed = $state.raw<readonly Choice[]>([]);

  constructor(
    readonly place: WritingPlace,
    text = "",
  ) {
    this.text = text;
  }

  /** Puts the name of something on the map in it; for a point of the ground, where that is. */
  name(text: string, script: string): void {
    this.text = `${this.text.trimEnd()} ${text} `.trimStart();
    if (script) this.pointed = [...this.pointed, { value: script, text }];
  }
}

/** How values are filled in one after the other: each that is taken opens the next. */
export type Filling = {
  /** The parameters of the function on the card that are known, by their place in the file, and are passed. */
  known: readonly number[];
  /** The path of the parameter whose own values are filled in, which ends it; null for all of the function's. */
  within: string | null;
};

/** An item that the user asked to delete. */
export type Deleting = {
  item: TreeItem;
  /** The triggers it would take a value away from that the script needs. */
  emptied: string[];
};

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
  /** The last change when the core refused it, and why. */
  refused = $state.raw<{ id: number; change: Partial<VariableInput>; why: string } | null>(null);
}

/** What the page keeps of one map while it is open. It has no `$derived`, which would end with the page that read it first. */
export class Here {
  /** The item selected; null until one is. Of a category whether its own grid shows, and not the one that it is a card on. */
  selected = $state.raw<{ id: number; entered: boolean } | null>(null);
  /** The categories that it was in at last, the nearest first, for when it goes. */
  around: readonly number[] = [];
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
  /** The trigger whose comment the user asked for, until its box has the cursor. */
  asksComment = $state.raw<number | null>(null);
  /** The blocks of functions the user closed, each by the function's id and its own number: `12 1`. */
  closed = $state<Record<string, boolean>>({});
  readonly variables = new VariableChanges();
  /** The variable whose values are open; null for none. */
  variable = $state.raw<number | null>(null);
  /** The line that is written; null for none. */
  writing = $state.raw<Writing | null>(null);
  /** The line of the opened trigger that the keys act on, by the id of its function. */
  line = $state.raw<number | null>(null);
  /** The parameter that is open: the function on the card, by its id, and the path from there. Null for none. */
  parameter = $state.raw<{ trigger: number; function: number; path: string } | null>(null);
  /** Null while a value that is taken closes. */
  filling = $state.raw<Filling | null>(null);
  /** The path of the value that was open last, whose word gets the focus back, or its line does. */
  rests = $state.raw<string | null>(null);
  /** The item it asks whether to delete. */
  deleting = $state.raw<Deleting | null>(null);
  menu = $state.raw<OpenMenu | null>(null);
  /** The item whose name is in a box to change, in its row or on its card, which clicking away does not change. */
  renaming = $state.raw<{ id: number; zone: Zone } | null>(null);
  /** The kind of the function copied last, which the core keeps with the map. */
  copied = $state.raw<{ map: MapInfo; kind: FunctionKind } | null>(null);
  /** Cards that were moved or folded, until the core's answer has them so. While the triggers are read only that never comes. */
  moved = $state.raw<Map<number, CardPlace> | null>(null);
  /** A card the grid is to bring into view. */
  flyTo = $state.raw<number | null>(null);
  /** What is to be brought into view: a function, by its id, or the line that is written. */
  reveals = $state.raw<number | "writing" | null>(null);
  /** How the grid of each category was left. */
  readonly views = new Map<number, { view: View; columns: number; kept: KeptColumns }>();
}
