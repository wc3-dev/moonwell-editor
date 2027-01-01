/** For the tests of the map's settings: a core with some of them, and a shell with the map open. */
import { render } from "@testing-library/svelte";
import { SvelteMap } from "svelte/reactivity";
import { vi } from "vitest";
import {
  connect,
  type Kind,
  type MapInfo,
  type PlayersView,
  type SettingSheet,
  type SheetView,
  type TechnologyView,
} from "../bridge/index.ts";
import { answered, FakeCore, idOf, mapAt } from "../bridge/testing.ts";
import { CampaignData } from "../campaign/index.ts";
import { campaignOf } from "../campaign/testing.ts";
import { Heading, type OpenMap, SettingsWindow, type Shell, view } from "../controls/index.ts";
import { fieldOf } from "../fields/testing.ts";
import { ObjectLists } from "../lists/index.ts";
import { entryOf } from "../lists/testing.ts";
import { mapSettings } from "./index.ts";

type Answer = ReturnType<typeof answered>;

const sheets: Partial<Record<SettingSheet, SheetView>> = {
  description: {
    readOnly: null,
    fields: [
      fieldOf({ id: "name", label: "Name", type: "string", value: "Mine", changed: true }),
      fieldOf({
        id: "text",
        label: "Description",
        type: "string",
        meta: "lines",
        value: "One\nTwo",
      }),
    ],
    choices: {},
    facts: [{ label: "Map Version", value: "7" }],
  },
  options: {
    readOnly: null,
    fields: [
      fieldOf({ id: "fog", label: "Terrain Fog", type: "bool", category: "Fog" }),
      fieldOf({
        id: "language",
        label: "Script Language",
        type: "choice",
        choice: "mapLanguage",
        category: "Game Data",
      }),
    ],
    choices: {
      mapLanguage: {
        flags: false,
        store: "int",
        entries: [
          { value: "0", label: "JASS", alternates: [], group: null, hidden: false },
          { value: "1", label: "Lua", alternates: [], group: null, hidden: false },
        ],
      },
    },
    facts: [],
  },
};

const playerOf = (number: number, more: Partial<PlayersView["players"][number]> = {}) =>
  ({
    number,
    name: `Player ${number + 1}`,
    controller: "none",
    race: "human",
    fixedStart: false,
    skin: "selected",
    ...more,
  }) as const;

/** The objects that the technology is of. */
const objects: Partial<Record<Kind, ReturnType<typeof entryOf>[]>> = {
  unit: [
    entryOf("hfoo", "Footman", { path: ["Human"] }),
    entryOf("hpea", "Peasant", { path: ["Human"] }),
    entryOf("ogru", "Grunt", { path: ["Orc"] }),
  ],
  item: [entryOf("ratc", "Claws", { path: ["Artifact"] })],
  ability: [entryOf("AHhb", "Holy Light", { path: ["Human"] })],
  upgrade: [
    entryOf("Rhme", "Swords", { path: ["Human"] }),
    entryOf("Rhde", "Defend", { path: ["Human"] }),
  ],
};

/** The settings at the other end of the bridge. The page is connected, and the shell has the map open. */
export class FakeSettings {
  readonly sheets = structuredClone(sheets);
  /** What it has while a campaign is open. */
  readonly campaign = campaignOf();
  players: PlayersView = {
    readOnly: null,
    customForces: true,
    fixed: false,
    players: Array.from({ length: 24 }, (_, number) =>
      playerOf(number, number < 2 ? { controller: "user" } : {}),
    ),
    forces: [
      { name: "Us", players: [0], shares: ["allied", "vision", "control", "advancedControl"] },
      { name: "Them", players: [1], shares: [] },
    ],
    allyPriorities: [{ player: 0, other: 1, priority: "low" }],
    enemyPriorities: [],
  };
  technology: TechnologyView = {
    readOnly: null,
    custom: ["techtree", "upgrades"],
    players: [0, 1],
    unavailable: [{ id: "hfoo", players: [0] }],
    upgrades: [{ id: "Rhme", level: 1, state: "researched", players: [1] }],
    levels: { Rhme: 3 },
  };
  /** What the test answers in place of this, by the message. */
  readonly answers: Record<string, () => Answer> = {};
  readonly said: { text: string; warn: boolean }[] = [];
  /** Whether the settings were asked to show, and not to close since. */
  shows = false;
  readonly core: FakeCore;
  readonly shell: Shell;
  readonly #map = new SvelteMap<"open", OpenMap>();
  // The same one all along: another one is another map to the page.
  readonly #info: MapInfo;
  #version = 0;

  /** @param isCampaign Whether a campaign is open, and no map. */
  constructor(isCampaign = false) {
    this.#info = mapAt("A", { isCampaign });
    this.core = new FakeCore(({ command, args }) => this.#answer(command, args as never));
    connect(this.core);
    const map = this.#map;
    this.shell = {
      get map() {
        return map.get("open") ?? null;
      },
      opening: false,
      problems: [],
      warnings: [],
      facts: [],
      beforeSave: async () => {},
      openMap: async () => {},
      say: (text, { warn = false } = {}) => void this.said.push({ text, warn }),
      keyOf: () => "",
      hasKey: () => false,
      visit: () => {},
      show: () => {},
      showSettings: (tab) => {
        this.shows = tab !== null;
      },
      shows: () => true,
      unfold: () => {},
      showObject: null,
      showSound: null,
      mapBeside: null,
      importer: null,
      usedBy: null,
    };
    this.change();
  }

  /** The settings are others now, as after an edit or an undo. */
  change(change: () => void = () => {}): void {
    change();
    const part = { version: ++this.#version, changes: 0 };
    const parts = {
      mapSettings: part,
      terrain: part,
      strings: part,
      objects: part,
      campaign: part,
      imports: part,
    };
    const state = {
      dirty: false,
      canUndo: false,
      canRedo: false,
      title: null,
      options: null,
      parts,
    };
    this.#map.set("open", { id: idOf("A"), info: this.#info, state });
  }

  /** What the core was asked by a message, in order. */
  asked(message: string): unknown[] {
    return this.core.asked
      .filter(({ command }) => command === message || command === `mapSettings.${message}`)
      .map(({ args }) => args);
  }

  #answer(command: string, args: { sheet: SettingSheet; kind: Kind }): Answer {
    if (command === "objects.tree") return answered(objects[args.kind] ?? []);
    if (command === "gameData.choices") return answered({});
    if (command === "imports.list" || command === "assets.list") return answered([]);
    if (command === "campaign.view") return answered(this.campaign);
    const message = command.replace("mapSettings.", "");
    const given = this.answers[message]?.();
    if (given) return given;
    if (message === "sheet") {
      return answered(
        this.sheets[args.sheet] ?? { readOnly: null, fields: [], choices: {}, facts: [] },
      );
    }
    if (message === "players" || message === "technology") return answered(this[message]);
    // An edit makes the map another one, which the page hears of before the answer.
    this.change();
    return answered();
  }
}

/** Shows the window of the settings with the map's own, once one of the subject's commands has opened it. */
export function showSettings(settings = new FakeSettings(), opens = "mapDescription") {
  const { shell } = settings;
  const closed = vi.fn();
  // Those of the terrain page, which has tests of its own.
  const ground = {
    size: view(Heading, { text: "The size" }),
    tileset: view(Heading, { text: "The tileset" }),
    closed,
  };
  const subject = mapSettings(shell, new ObjectLists(shell), ground, new CampaignData(shell));
  const run = (id: string) =>
    [...subject.commands, ...(subject.everywhere ?? [])].find((each) => each.id === id)?.run();
  run(opens);
  const tab = subject.settings;
  if (!tab) throw new Error("It has no settings.");
  const oncancel = vi.fn();
  const { unmount } = render(SettingsWindow, { tabs: [tab], tab, ontab: vi.fn(), oncancel });
  return { settings, subject, run, closed, oncancel, unmount };
}
