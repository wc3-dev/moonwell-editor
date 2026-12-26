import type { Component } from "svelte";
import type { Kind, MapInfo, MapPick, MapState } from "../bridge/index.ts";
import { t } from "./text.ts";

/** An icon of the page (Lucide's). */
export type Icon = Component<{ size?: number }>;

/**
 * What a subject of the editor, such as the objects, hands the shell. The shell knows nothing else of it, and a subject
 * knows the shell only as `Shell`.
 */
export type Subject = {
  page: Page;
  commands: Command[];
  /** Those that count on every page, such as what changes the whole map. */
  everywhere?: Command[];
  /** What of it is changed and not saved, such as `2 objects`; "" for nothing. */
  changed?: (state: MapState) => string;
  /** What it knows of the open map as a whole, for the inspector while nothing is selected. */
  facts?: () => Fact[];
  /** For the subject whose page shows the map: has the user point at something there. Null when they gave up. */
  pick?: (what: MapPick) => Promise<Picked | null>;
  /** For the subject whose page shows the objects: goes to one of them. */
  showObject?: (kind: Kind, id: string) => void;
};

/** Something to say of a map: what it is, and what it is for this one. */
export type Fact = {
  name: string;
  value: string;
  /** Whether the value is a path or an id. */
  mono?: boolean;
};

/** What the user can point at on the map. */
export type { MapPick };

/** What the user pointed at on the map: a thing, by the name the map's script has for it, or a point of the ground. */
export type Picked = { script: string } | { x: number; y: number };

/** The areas that fold away and have a size of their own: a width, or for the shelf a height, which the console has too. */
export type AreaName = "contents" | "shelf" | "inspector";

/** A subject's page, by the areas of the window (docs/dev.md, "The areas"). One that it does not name is not there. */
export type Page = {
  /** The id of the command that shows it, such as `showTerrain`. */
  id: string;
  /** That command's keys out of the box; without this it has none. */
  keys?: string[];
  name: string;
  /** What the switch between the pages calls it: its name in one word. */
  short?: string;
  icon: Icon;
  /** Why there is nothing on it to show now, for the tooltip of its button, which is off then; "" when there is. */
  empty?: () => string;
  /** The work itself: the map, an object's fields, the cards, the code. */
  stage: View;
  /** Over the stage: the tools or what makes something new at its left, and how the stage shows at its right. */
  toolbar?: View;
  /** At the left: what the map has, to pick from. */
  contents?: View;
  /** Under the stage: how the tool in hand is set, and what the next click makes. */
  shelf?: View;
  /** At the right: the values of what is selected. */
  inspector?: View;
  /** What the mouse does now, for the status bar; "" for nothing to say. */
  hint?: () => string;
};

/**
 * What lies over the shelf in every editor, also while no map is open: the shells, what is wrong with the map, and what came of
 * playing it.
 */
export type Console = {
  /** Whether it shows. */
  readonly open: boolean;
  /** Whether a game runs that the map is played in. */
  readonly playing: boolean;
  /** They count on every page. */
  commands: Command[];
  /** Hides it, as the user asks for the shelf. */
  close(): void;
  /** Shows what is wrong with the map, and what the last save warned of. */
  showProblems(): void;
  /** It stays on the page while the console is hidden. */
  view: View;
  /** What the general settings have for it. */
  setting: View;
};

/** A component of a subject, which the shell gives a place. */
export type View = {
  // biome-ignore lint/suspicious/noExplicitAny: `view` checks that the props are the component's own.
  component: Component<any>;
  props: Record<string, unknown>;
};

/** A component with its props. */
export function view<Props extends Record<string, unknown>>(
  component: Component<Props>,
  props: Props,
): View {
  return { component, props };
}

/** The menus at the top of the window, in their order. */
export const menuNames = ["file", "edit", "view", "map", "help"] as const;
export type MenuName = (typeof menuNames)[number];

/** Something the user can ask for. */
export type Command = {
  /**
   * Its name in `hotkeys.json`, which is public: it stays the same from version to version. Subjects may share one, such as
   * `copy`: the one whose page shows runs.
   */
  id: string;
  /** Its name to show. */
  name: string;
  /**
   * The menu that has it, and the group of that menu, whose lowest comes first: `edit.2`. Only what sets the tool in hand is in
   * none, as the shelf and the toolbar have it.
   */
  menu?: `${MenuName}.${number}`;
  /** Its keys out of the box, such as `Ctrl+Shift+Z`. The user can give it others. */
  keys: string[];
  /** Whether there is something for it to do now; always, without this. */
  ready?: () => boolean;
  /** True for what a text box does by itself, such as undo: while the user types in one, its keys are the box's. */
  boxHasIt?: boolean;
  /** True for what would go past an open menu or panel to the page under it, such as Delete: its keys are the panel's. */
  panelHasIt?: boolean;
  run: () => unknown;
};

/** What the shell gives every subject. */
export type Shell = {
  /** The open map; null with none. */
  readonly map: OpenMap | null;
  /** What was found wrong with the open map as it was read. */
  readonly problems: readonly string[];
  /** What the last save warned of. */
  readonly warnings: readonly string[];
  /** What there is to say of the open map as a whole: what its files say, and what the subjects know. */
  readonly facts: readonly Fact[];
  /** Shows a short message in the status bar for a while. */
  say(text: string, options?: Notice): void;
  /** The first of a command's keys as the page shows it, such as `Ctrl C`; "" for none. */
  keyOf(command: string): string;
  /** The user is at another place now. Back and forward go to it, on the page that shows now. */
  visit(place: Place): void;
  /** Shows a page, by its id. */
  show(page: string): void;
  /** Brings back an area of the page that the user has folded away, as they ask for something in it. */
  unfold(area: AreaName): void;
  /**
   * Has the user point at something on the map, on the page that shows it, and then shows this page again. It gives null when
   * they gave up. Null itself when no page can ask them.
   */
  readonly pick: ((what: MapPick) => Promise<Picked | null>) | null;
  /** Goes to an object on the page that shows them. Null when there is no such page. */
  readonly showObject: ((kind: Kind, id: string) => void) | null;
};

/** Something the user has looked at, such as an object, for back and forward. */
export type Place = {
  /** The same for the same place, and for no other. */
  key: string;
  /** What to call it now. */
  name: () => string;
  /** What stands small beside its name, such as its id. */
  note: string;
  /** Goes there again. */
  show: () => unknown;
  /** The user leaves it: what is to be as it was when they come back, such as how far it was scrolled, is kept here. */
  leave?: () => void;
};

export type Notice = {
  /** True for something that went wrong. */
  warn?: boolean;
  /** What its tooltip says after the message. */
  more?: string;
};

/** The open map and where it stands. */
export type OpenMap = {
  /** What it is: another object once another map is open, or this one was read again. */
  readonly info: MapInfo;
  readonly state: MapState;
};

/** A name with the first key of each of some commands after it, for a tooltip: `Copy (Ctrl C)`. */
export function nameWithKey(
  shell: Pick<Shell, "keyOf">,
  name: string,
  ...commands: string[]
): string {
  const keys = commands.map((command) => shell.keyOf(command)).filter(Boolean);
  return keys.length > 0 ? t("topBar.withKey", { name, key: keys.join(", ") }) : name;
}
