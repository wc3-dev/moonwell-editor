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
  /** What of it is changed and not saved, such as `2 objects`; "" for nothing. */
  changed?: (state: MapState) => string;
  /** What it knows of the open map as a whole, for the settings' page on the map. */
  facts?: () => Fact[];
  /** For the subject whose page shows the map: has the user point at something there. Null when they gave up. */
  pick?: (what: MapPick) => Promise<Picked | null>;
  /** For the subject whose page shows the objects: goes to one of them. */
  showObject?: (kind: Kind, id: string) => void;
};

/** Something to say of a map: what it is, and what it is for this one. */
export type Fact = { name: string; value: string };

/** What the user can point at on the map. */
export type { MapPick };

/** What the user pointed at on the map: a thing, by the name the map's script has for it, or a point of the ground. */
export type Picked = { script: string } | { x: number; y: number };

/** A subject's page, which shows in the window while its button in the header is on. */
export type Page = {
  /** The id of the command that shows it, such as `showTerrain`. */
  id: string;
  /** That command's keys out of the box; without this it has none. */
  keys?: string[];
  name: string;
  icon: Icon;
  /** Why there is nothing on it to show now, for the tooltip of its button, which is off then; "" when there is. */
  empty?: () => string;
  view: View;
  /** What stands in the header while it shows. */
  tools?: View;
};

/** What shows under every page, also while no map is open, such as the terminal. */
export type Panel = {
  /** What the menu calls it. */
  name: string;
  /** Shows and hides it. Its key works on every page. */
  toggle: Command;
  /** It takes no room while it is hidden. */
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

/** Something the user can ask for. */
export type Command = {
  /**
   * Its name in `hotkeys.json`, which is public: it stays the same from version to version. Subjects may share one, such as
   * `copy`: the one whose page shows runs.
   */
  id: string;
  /** Its name to show. */
  name: string;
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
  /** Shows a short message in the status bar for a while. */
  say(text: string, options?: Notice): void;
  /** The first of a command's keys as the page shows it, such as `Ctrl C`; "" for none. */
  keyOf(command: string): string;
  /** The user is at another place now. Back and forward go to it, on the page that shows now. */
  visit(place: Place): void;
  /** Shows a page, by its id. */
  show(page: string): void;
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
  return keys.length > 0 ? t("header.withKey", { name, key: keys.join(", ") }) : name;
}
