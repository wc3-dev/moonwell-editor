/** For the tests of the Campaign Editor: a core with a campaign that it edits as the real one does, and a shell with that open. */
import { SvelteMap } from "svelte/reactivity";
import { vi } from "vitest";
import {
  type ButtonView,
  type CampaignView,
  connect,
  type SetButtonArgs,
} from "../bridge/index.ts";
import { answered, FakeCore, idOf, mapAt, refused } from "../bridge/testing.ts";
import type { OpenMap, Shell } from "../controls/index.ts";
import { fieldOf } from "../fields/testing.ts";

type Answer = ReturnType<typeof answered>;

/** What the messages take, all together. */
type Args = Omit<SetButtonArgs, "map"> & {
  map: string;
  to: number;
  name: string;
  file: string | null;
  files: string[] | null;
};

export const saga = "C:\\Saga.w3n";

export const buttonOf = (
  title: string,
  map: string,
  more: Partial<ButtonView> = {},
): ButtonView => ({
  chapter: "Chapter",
  title,
  map,
  visible: true,
  cinematic: false,
  missing: false,
  ...more,
});

/** A campaign with some buttons and maps, as the core tells of it. */
export function campaignOf(buttons: ButtonView[] = [], maps: string[] = []): CampaignView {
  return {
    readOnly: null,
    general: [
      fieldOf({ id: "name", label: "Name", type: "string", value: "Saga", changed: true }),
      fieldOf({ id: "author", label: "Author", type: "string", value: "Unknown" }),
    ],
    screen: [fieldOf({ id: "fog", label: "Terrain Fog", type: "bool", category: "Fog" })],
    choices: {},
    facts: [{ label: "Campaign Version", value: "3" }],
    buttons,
    maps: maps.map((name) => mapOf(name, buttons)),
  };
}

const mapOf = (name: string, buttons: readonly ButtonView[]) => ({
  name,
  path: `${saga}\\${name}`,
  size: 2048,
  buttons: buttons.filter(({ map }) => map === name).length,
});

export class FakeCampaign {
  view: CampaignView;
  readonly core: FakeCore;
  readonly shell: Shell;
  readonly said: { text: string; warn: boolean }[] = [];
  readonly openMap = vi.fn(async () => {});
  /** What the user chooses in the system's dialog; undefined where the core has no window. */
  chosen: string[] | null | undefined = null;
  readonly #map = new SvelteMap<string, OpenMap>();
  readonly #info = mapAt(saga, { archive: true, isCampaign: true });
  #version = 0;

  constructor(view: CampaignView = campaignOf()) {
    this.view = view;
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
      openMap: this.openMap,
      say: (text, { warn = false } = {}) => void this.said.push({ text, warn }),
      keyOf: () => "",
      hasKey: () => false,
      visit: () => {},
      show: () => {},
      showSettings: () => {},
      shows: () => true,
      unfold: () => {},
      showObject: null,
      showSound: null,
      mapBeside: null,
      importer: null,
      usedBy: null,
    };
    this.change(() => {});
  }

  /** The campaign is another one now, as after an edit or an undo. */
  change(change: (view: CampaignView) => void): void {
    this.view = structuredClone(this.view);
    change(this.view);
    const { buttons } = this.view;
    this.view.maps = this.view.maps.map((map) => ({
      ...map,
      buttons: mapOf(map.name, buttons).buttons,
    }));
    const part = { version: ++this.#version, changes: this.#version - 1 };
    const parts = { campaign: part, strings: part, imports: part };
    const state = {
      dirty: false,
      canUndo: false,
      canRedo: false,
      title: "Saga",
      options: null,
      parts,
    };
    this.#map.set("open", { id: idOf(saga), info: this.#info, state });
  }

  /** What the core was asked by a message, in order. */
  asked(message: string): unknown[] {
    return this.core.asked
      .filter(({ command }) => command === `campaign.${message}`)
      .map(({ args }) => args);
  }

  #add(files: string[]): Answer {
    const names = files.map((file) => file.split("\\").at(-1) ?? file);
    const added = names.filter((name) => name.endsWith(".w3x"));
    this.change((view) => view.maps.push(...added.map((name) => mapOf(name, view.buttons))));
    const left = names
      .filter((name) => !added.includes(name))
      .map((path) => ({ path, taken: false, reason: "It is no map." }));
    return answered({ added, left });
  }

  #edited(change: (view: CampaignView) => void, answer: unknown = null): Answer {
    this.change(change);
    return answered(answer);
  }

  #answer(command: string, args: Args): Answer | undefined {
    const { button, map, to, name } = args;
    const place = ({ maps }: CampaignView) => maps.findIndex((each) => each.name === map);
    switch (command.replace("campaign.", "")) {
      case "view":
        return answered(this.view);
      case "addMaps": {
        const files = args.files ?? this.chosen;
        if (files === undefined) return refused("noDialogs");
        return files === null ? answered(null) : this.#add(files);
      }
      case "addButton":
        return this.#edited(
          ({ buttons }) => buttons.push(buttonOf("Untitled Button", map ?? "")),
          this.view.buttons.length,
        );
      case "setButton": {
        const { button: _, ...values } = args;
        if (values.title === "refused") return refused("badValue", "No such title.");
        return this.#edited(({ buttons }) => Object.assign(buttons[button] ?? {}, values));
      }
      case "removeButton":
        return this.#edited(({ buttons }) => buttons.splice(button, 1));
      case "moveButton":
        return this.#edited(({ buttons }) => buttons.splice(to, 0, ...buttons.splice(button, 1)));
      case "moveMap":
        return this.#edited((view) => view.maps.splice(to, 0, ...view.maps.splice(place(view), 1)));
      case "removeMap":
        return this.#edited((view) => {
          view.maps.splice(place(view), 1);
          for (const each of view.buttons) each.missing ||= each.map === map;
        });
      case "renameMap": {
        const now = /\.w3[xm]$/i.test(name) ? name : `${name}.w3x`;
        return this.#edited((view) => {
          view.maps[place(view)] = mapOf(now, view.buttons);
          for (const each of view.buttons) if (each.map === map) each.map = now;
        });
      }
      case "replaceMap":
      case "exportMap":
        return this.chosen === undefined && args.file === null
          ? refused("noDialogs")
          : answered(this.chosen !== null);
    }
    return undefined;
  }
}
