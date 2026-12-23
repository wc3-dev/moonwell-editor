import type { Component } from "svelte";
import type { MapInfo, MapState } from "../bridge/index.ts";

/** An icon of the page (Lucide's). */
export type Icon = Component<{ size?: number }>;

/**
 * What a subject of the editor, such as the objects, hands the shell. The shell knows nothing else of it, and a subject
 * knows the shell only as `Shell`.
 */
export type Subject = {
  page: Page;
  commands: Command[];
};

/** A subject's page, which shows in the window while its button in the header is on. */
export type Page = {
  name: string;
  icon: Icon;
  // biome-ignore lint/suspicious/noExplicitAny: `page` checks that the props are the component's own.
  view: Component<any>;
  props: Record<string, unknown>;
};

/** A page of a component with its props. */
export function page<Props extends Record<string, unknown>>(
  name: string,
  icon: Icon,
  view: Component<Props>,
  props: Props,
): Page {
  return { name, icon, view, props };
}

/** Something the user can ask for. */
export type Command = {
  /** Its name in `hotkeys.json`. Subjects may share one, such as `copy`: the one whose page shows runs. */
  id: string;
  /** Its name to show. */
  name: string;
  /** Its keys out of the box, such as `Ctrl+Shift+Z`. */
  keys: string[];
  /** Whether there is something for it to do now; always, without this. */
  ready?: () => boolean;
  /** True for what a text box does by itself, such as undo: while the user types in one, the key is the box's. */
  boxHasIt?: boolean;
  run: () => unknown;
};

/** What the shell gives every subject. */
export type Shell = {
  /** The open map; null with none. */
  readonly map: OpenMap | null;
  /** Shows a short message in the status bar for a while. */
  say(text: string, options?: Notice): void;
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
