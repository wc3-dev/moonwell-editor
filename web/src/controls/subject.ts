import type { Component } from "svelte";
import type {
  CompositeOpenMapArgs,
  Kind,
  MapInfo,
  MapPick,
  MapState,
  PieceMap,
  TriggerUses,
} from "../bridge/index.ts";
import type { SideGroup } from "./SettingsWindow.svelte";
import { t } from "./text.ts";

/** An icon of the page, one of our drawings (`icons.ts`, `drawings.ts`). */
export type Icon = Component<{ size?: number; class?: string }>;

/** What can be open: a map, and beside it a campaign of several (`.w3n`). The user is at one of the two. */
export type Opened = "map" | "campaign";

/**
 * What a subject of the editor, such as the objects, hands the shell. The shell knows nothing else of it, and a subject
 * knows the shell only as `Shell`.
 */
export type Subject = {
  /** What it is for: its page and its commands are there only while the user is at that. Without this it is for both. */
  of?: Opened;
  /** Without one it has a tab in the window of the settings (`settings`). */
  page?: Page;
  /** For what has a tab there in the place of a page. Its commands count while that shows. */
  settings?: SettingsTab;
  /** What it asks the user, over whichever page shows. */
  dialogs?: View;
  commands: Command[];
  /** Those that count on every page, such as what changes the whole map. */
  everywhere?: Command[];
  /** What the mouse does on its stage, for the list of all hotkeys. */
  gestures?: () => Gesture[];
  /** What of it is changed and not saved, such as `2 objects`; "" for nothing. */
  changed?: (state: MapState) => string;
  /** What it has to do before the map is saved or played, such as to bring the minimap's picture up to date. It never fails. */
  beforeSave?: () => Promise<void>;
  /** What it knows of the open map as a whole, for the inspector while nothing is selected. */
  facts?: () => Fact[];
  /** For the subject whose page shows the map: that map, for another page to have beside its own work. */
  mapBeside?: (beside: MapBeside) => View;
  /** For the subject whose page shows the objects: goes to one of them. */
  showObject?: (kind: Kind, id: string) => void;
  /** For the subject whose page shows the sounds: goes to one of them, by its number. */
  showSound?: (number: number) => void;
  /** For the subject that has the triggers. */
  usedBy?: UsedBy;
  /** For the subject that has the map's files: brings some in for the others. */
  importer?: Importer;
  /** For the subject that has the map's ground: makes a composite map of it with that of others. */
  compositeMaker?: CompositeMaker;
};

/** A subject that has a page. */
export type PageSubject = Subject & { page: Page };

/** A tab in the window of the settings: the preferences, or what a subject has settings of. */
export type SettingsTab = {
  /** What it goes by (`Shell.showSettings`). */
  readonly id: string;
  readonly name: string;
  /** Whether there is something to set now; always, without this. */
  ready?(): boolean;
  /** The parts in its menu. */
  readonly groups: readonly SideGroup[];
  /** The part that shows, and how another one does. */
  readonly shown: string;
  show(part: string): void;
  /** What shows the part. */
  readonly view: View;
  /** Whether that fills the window and scrolls by itself. */
  readonly fills?: boolean;
  /** The window has closed. */
  closed?(): void;
};

/** Which triggers use something on the map. */
export type UsedBy = {
  /** Finds them, by the names that the map's script has for some things, such as `gg_snd_Horn`. */
  find: (names: string[]) => Promise<TriggerUses>;
  /** Goes to one of them. */
  show: (trigger: number) => void;
};

/** Brings files of the user's into the map, for a page that needs some of its own kinds. */
export type Importer = {
  /** Has the user choose files, by their extensions (`.wav`), and imports them. It gives their paths in the map; none for none. */
  bring: (extensions: readonly string[]) => Promise<string[]>;
  /**
   * Has the user choose a file, by its extension, and puts it in the place of one of the map's, or of the game's for this map. True
   * when it did.
   */
  replace: (path: string, extensions: readonly string[]) => Promise<boolean>;
};

/** Makes the open map a composite map, with the terrain of others. */
export type CompositeMaker = {
  /** What there is to know of the open map, as it is now. */
  look: () => Promise<PieceMap>;
  /** Adds them, goes to the map, and gives what the user should know. */
  make: (args: CompositeOpenMapArgs) => Promise<string[]>;
};

/** Something the mouse does: what, and how the user has it do that. */
export type Gesture = { does: string; how: string };

/** Something to say of a map: what it is, and what it is for this one. */
export type Fact = {
  name: string;
  value: string;
  /** Whether the value is a path or an id. */
  mono?: boolean;
};

/** What the user can point at on the map. */
export type { MapPick };

/** What the user points at on a map that shows beside another page's work. */
export type Pointed = {
  what: MapPick;
  /** The name the map's script has for it; "" for a point of the ground. */
  script: string;
  /** What to call it, such as `Footman 0001`; "" for a point. */
  name: string;
  /** The id of its type, such as `hfoo`; "" for what has none. */
  typeId: string;
  x: number;
  y: number;
};

/** A place on the map: where something is that the script has a name for, or a point. */
export type MapSpot = { script: string } | { x: number; y: number };

/** Things as they would come to stand on the map. */
export type MapGhost = {
  kind: "unit" | "item" | "destructable";
  typeId: string;
  /** Who owns it, 0 for player 1. */
  owner: number;
  count: number;
  /** Which way it faces, in degrees. */
  facing: number;
  at: MapSpot;
};

/** What another page has the map do beside its own work. What it says here can change at any time. */
export type MapBeside = {
  /** What can be clicked, the first that is under the mouse; none while the map only shows. */
  readonly takes: readonly MapPick[];
  /** Whether a click is waited for: what can be clicked stands out then. */
  readonly asks: boolean;
  /** What stands out, by its name in the script. */
  readonly names: readonly string[];
  readonly spots: readonly MapSpot[];
  readonly ghosts: readonly MapGhost[];
  /** What a click on something would do, for the line at the foot of the map. */
  saysOf(pointed: Pointed): string;
  pick(pointed: Pointed): void;
  over(pointed: Pointed | null): void;
};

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
  /** What the switch between the campaign's pages calls it, where that is something else than `short`. */
  inCampaign?: string;
  icon: Icon;
  /**
   * What it shows now, as a place to go back to. Null while that is nothing in particular: the page itself is the place then, as one
   * without this always is.
   */
  place?: () => Place | null;
  /** The work itself: the map, an object's fields, a trigger's lines, the code. */
  stage: View;
  /** Over the stage: the tools or what makes something new at its left, and how the stage shows at its right. */
  toolbar?: View;
  /** At the left: what the map has, to pick from. */
  contents?: View;
  /** Under the stage: how the tool in hand is set, and what the next click makes. A page can have it at times only. */
  shelf?: View | undefined;
  /** At the right: the values of what is selected. */
  inspector?: View;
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
export const menuNames = ["file", "edit", "view", "tools", "help"] as const;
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
   * The menu that has it, and the group of that menu, whose lowest comes first: `edit.2`. What sets the tool in hand is in none, as the
   * shelf and the toolbar have it, and neither is what goes to one part of a window or of a page that another command shows.
   */
  menu?: `${MenuName}.${number}`;
  /** Its keys out of the box, such as `Ctrl+Shift+Z`. The user can give it others. */
  keys: string[];
  /** What it is for, where its subject is for both a map and a campaign. */
  of?: Opened;
  /** Whether there is something for it to do now; always, without this. */
  ready?: () => boolean;
  /**
   * For what a text box does by itself: its keys are the box's while the cursor is in one. With `typed`, as for undo, only as long as
   * typing in it is the last thing the user did.
   */
  boxHasIt?: boolean | "typed";
  /** True for what would go past an open menu or panel to the page under it, such as Delete: its keys are the panel's. */
  panelHasIt?: boolean;
  /** True for what switches something on and off: a key held down does it once. */
  once?: boolean;
  run: () => unknown;
};

/** What the shell gives every subject. */
export type Shell = {
  /** The open map, or the open campaign: the one that the user is at. Null while there is none. */
  readonly map: OpenMap | null;
  /**
   * Whether another map is on its way, or this one read again. The core does what it is asked from then on with that one, so nothing is
   * to be sent for the map that shows still.
   */
  readonly opening: boolean;
  /** What was found wrong with the open map as it was read. */
  readonly problems: readonly string[];
  /** What the last save warned of. */
  readonly warnings: readonly string[];
  /** What there is to say of the open map as a whole: what its files say, and what the subjects know. */
  readonly facts: readonly Fact[];
  /** Has every subject do what it has to before the map is saved or played (`Subject.beforeSave`). */
  beforeSave(): Promise<unknown>;
  /** Shows a short message in the status bar for a while. */
  say(text: string, options?: Notice): void;
  /** Opens another map, such as one of the campaign's beside that, once the user has said what happens to what is not saved. */
  openMap(path: string): Promise<void>;
  /** The first of a command's keys as the page shows it, such as `Ctrl C`; "" for none. */
  keyOf(command: string): string;
  /** Whether a key press runs a command now, for what takes the other keys as something typed. */
  hasKey(press: KeyboardEvent): boolean;
  /** The user is at another place on the page that shows now. Back and forward go to it. The pages themselves the shell visits. */
  visit(place: Place): void;
  /** Shows a page, by its id. */
  show(page: string): void;
  /** Opens the window of the settings on a tab, by its id, or goes to that there; closes it for null. */
  showSettings(tab: string | null): void;
  /** Whether a page shows, by its id. */
  shows(page: string): boolean;
  /** Brings back an area of the page that the user has folded away, as they ask for something in it. */
  unfold(area: AreaName): void;
  /** The map, to show beside the page's own work. Null when no page has one. */
  readonly mapBeside: ((beside: MapBeside) => View) | null;
  /** Goes to an object on the page that shows them. Null when there is no such page. */
  readonly showObject: ((kind: Kind, id: string) => void) | null;
  /** Goes to one of the map's sounds on the page that shows them. Null when there is no such page. */
  readonly showSound: ((number: number) => void) | null;
  /** Finds the triggers that use something on the map, and goes to one. Null when no page has the triggers. */
  readonly usedBy: UsedBy | null;
  /** Brings files into the map, with this page still showing. Null when nothing can. */
  readonly importer: Importer | null;
};

/** Something the user has looked at, such as an object, for back and forward. */
export type Place = {
  /** The same for the same place, and for no other. */
  key: string;
  /** What to call it now. */
  name: () => string;
  /** What stands small beside its name, such as its id. */
  note: string;
  /** Whether it is there still, when it can go: back and forward pass one that has gone. */
  there?: () => boolean;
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
  /**
   * Another number for each map that is opened, by which a page keeps what the user has open and chosen. It stays when the map is read
   * again or saved as another one, as to the user it is the same map. What goes by a number that the core counts anew then, such as a
   * placed thing, goes by `info`.
   */
  readonly id: number;
  /** What it is: another object once another map is open, or this one was read again, as it is when it is saved as another one too. */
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
