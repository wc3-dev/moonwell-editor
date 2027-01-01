import {
  type ButtonView,
  type CampaignMapView,
  inSystemDialog,
  isRefusal,
  part,
  type SetButtonArgs,
} from "../bridge/index.ts";
import {
  isTyping,
  PerMap,
  type Shell,
  sayWhy,
  sendTyped,
  t,
  tCount,
  tried,
} from "../controls/index.ts";
import { settings } from "../settings/index.ts";
import type { CampaignData } from "./data.svelte.ts";
import { type Chosen, Here } from "./here.svelte.ts";

const messages = part("campaign");

/** Values of a button that can be set. */
export type ButtonValues = Omit<SetButtonArgs, "button">;

/** The Campaign Editor: the maps of a campaign, and the buttons of its screen that open them. */
export class CampaignEditor {
  readonly data: CampaignData;
  readonly #shell: Shell;

  readonly #map = $derived.by(() => this.#shell.map?.id);
  readonly #here = new PerMap(() => new Here());

  /** What the user has chosen here. Another campaign starts anew. */
  readonly here: Here = $derived.by(() => this.#here.of(this.#map));

  readonly maps: readonly CampaignMapView[] = $derived.by(() => this.data.view?.maps ?? []);
  readonly buttons: readonly ButtonView[] = $derived.by(() => this.data.view?.buttons ?? []);

  /** The place of the button chosen; -1 for none, as when an undo took it away. */
  readonly buttonAt: number = $derived.by(() => {
    const { chosen } = this.here;
    return chosen && "button" in chosen && chosen.button < this.buttons.length ? chosen.button : -1;
  });
  readonly button: ButtonView | null = $derived.by(() => this.buttons[this.buttonAt] ?? null);

  /** The place of the map chosen; -1 for none. */
  readonly mapAt: number = $derived.by(() => {
    const { chosen } = this.here;
    return chosen && "map" in chosen ? this.maps.findIndex(({ name }) => name === chosen.map) : -1;
  });
  readonly map: CampaignMapView | null = $derived.by(() => this.maps[this.mapAt] ?? null);

  /** The map that is chosen, or that the button chosen opens; null for none and for one that the campaign does not have. */
  readonly opened: CampaignMapView | null = $derived.by(() => {
    const { button, map } = this;
    const own = map ?? (button && this.maps.find(({ name }) => isSame(name, button.map)));
    return own && own.size !== null ? own : null;
  });

  constructor(shell: Shell, data: CampaignData) {
    this.#shell = shell;
    this.data = data;
  }

  /** Why the campaign cannot be shown or edited; "" when it can. */
  get problem(): string {
    return this.data.problem || (this.data.view?.readOnly ?? "");
  }

  get editable(): boolean {
    return this.data.editable;
  }

  readonly keyOf = (command: string): string => this.#shell.keyOf(command);

  /** The places of the buttons that open a map. */
  buttonsOf(map: string): number[] {
    return this.buttons.flatMap((button, at) => (isSame(button.map, map) ? [at] : []));
  }

  readonly choose = (chosen: Chosen | null): void => {
    // What is typed is for what is chosen still.
    sendTyped();
    this.here.chosen = chosen;
  };

  /** Waits for an edit until the page shows it. Null when it was refused, or gave nothing. */
  async #edited<Answer>(edit: () => Promise<Answer>): Promise<Answer | null> {
    let answer: Answer | null = null;
    await tried(this.#shell, async () => {
      answer = await edit();
      await this.data.caughtUp();
    });
    return answer;
  }

  /** The same for one whose answer says nothing. True when it worked. */
  async #did(edit: () => Promise<unknown>): Promise<boolean> {
    const done = await this.#edited(async () => {
      await edit();
      return true;
    });
    return done === true;
  }

  // Its buttons.

  /** Adds a button at the end: for the map chosen, or else for the first that no button opens yet. */
  readonly addButton = async (): Promise<void> => {
    const { here, map } = this;
    const button = await this.#edited(() => messages.addButton({ map: map?.name ?? null }));
    if (button !== null && here === this.here) here.chosen = { button };
  };

  /** Sets values of a button. False when they were refused. */
  readonly setButton = (button: number, values: ButtonValues): Promise<boolean> =>
    this.#did(() => messages.setButton({ button, ...values }));

  async #removeButton(button: number): Promise<void> {
    const { here } = this;
    const title = this.buttons[button]?.title ?? "";
    if (!(await this.#did(() => messages.removeButton({ button })))) return;
    if (here === this.here) {
      const left = Math.min(button, this.buttons.length - 1);
      here.chosen = left < 0 ? null : { button: left };
    }
    this.#sayUndo(t("campaign.removedButton", { name: title }));
  }

  // Its maps.

  /** Adds maps that the user chooses. */
  readonly addMaps = async (): Promise<void> => {
    const { here } = this;
    const added = await this.#asking(
      { title: t("campaign.addMaps.title"), action: t("campaign.add") },
      (path) => messages.addMaps({ files: path === null ? null : [path] }),
    );
    if (!added || here !== this.here) return;
    const map = added.added.at(-1);
    if (map !== undefined && !isTyping()) this.choose({ map });
    if (added.added.length > 0) this.#shell.say(tCount("campaign.addedMaps", added.added.length));
    if (added.left.length > 0) here.question = { about: "left", left: added.left };
  };

  /** Puts another map in the place of the one chosen, which keeps its name. */
  readonly replaceMap = async (): Promise<void> => {
    const name = this.map?.name;
    if (name === undefined) return;
    const done = await this.#asking(
      { title: t("imports.replace.title", { name }), action: t("imports.replace") },
      (file) => messages.replaceMap({ map: name, file }),
    );
    if (done) this.#shell.say(t("imports.replaced", { name }));
  };

  /** Saves the map chosen as a file of its own. */
  readonly exportMap = async (): Promise<void> => {
    const name = this.opened?.name;
    if (name === undefined) return;
    const done = await this.#asking(
      { title: t("imports.export.title", { name }), action: t("imports.export") },
      (file) => messages.exportMap({ map: name, file }),
    );
    if (done) this.#shell.say(t("campaign.exported", { name }));
  };

  /** Has the user type another name for the map chosen, in the contents. */
  readonly startRename = (): void => {
    if (!this.map || !this.editable) return;
    this.#shell.unfold("contents");
    this.here.renaming = this.map.name;
  };

  /** Gives a map the name typed, or keeps the one it has when the user gave it up. */
  readonly renamed = async (map: string, name: string | null): Promise<void> => {
    this.here.renaming = null;
    if (name !== null) await this.rename(map, name);
  };

  /** Gives a map another name, which its buttons follow. False when it was refused. */
  readonly rename = async (map: string, name: string): Promise<boolean> => {
    const { here } = this;
    const at = this.maps.findIndex((each) => each.name === map);
    if (!(await this.#did(() => messages.renameMap({ map, name: name.trim() })))) return false;
    const { chosen } = here;
    const now = this.maps[at];
    if (here === this.here && now && chosen && "map" in chosen && chosen.map === map)
      here.chosen = { map: now.name };
    return true;
  };

  /** Takes a map out of the campaign. An undo brings it back. */
  readonly removeMap = async (map: string): Promise<void> => {
    const { here } = this;
    here.question = null;
    const at = this.maps.findIndex(({ name }) => name === map);
    if (!(await this.#did(() => messages.removeMap({ map })))) return;
    if (here === this.here) {
      const next = this.maps[Math.min(at, this.maps.length - 1)];
      here.chosen = next ? { map: next.name } : null;
    }
    this.#sayUndo(t("campaign.removedMap", { name: map }));
  };

  /** Opens the map chosen, or that of the button chosen, beside the campaign. */
  readonly openMap = async (): Promise<void> => {
    if (this.opened) await this.#shell.openMap(this.opened.path);
  };

  // What is done with either.

  /** Takes away what is chosen. It asks first for a map that buttons open, unless the settings have it ask nothing. */
  readonly remove = async (): Promise<void> => {
    if (!this.editable) return;
    sendTyped();
    const { buttonAt, map } = this;
    if (buttonAt >= 0) await this.#removeButton(buttonAt);
    else if (map && map.buttons > 0 && settings.confirm)
      this.here.question = { about: "remove", map: map.name, buttons: map.buttons };
    else if (map) await this.removeMap(map.name);
  };

  /** Whether what is chosen can go so many places on. */
  canMove(by: 1 | -1): boolean {
    const { buttonAt, buttons, mapAt, maps } = this;
    const [at, count] = buttonAt >= 0 ? [buttonAt, buttons.length] : [mapAt, maps.length];
    return this.editable && at >= 0 && at + by >= 0 && at + by < count;
  }

  /** Changes places with the one before or after it. */
  readonly move = async (by: 1 | -1): Promise<void> => {
    const { buttonAt, mapAt } = this;
    if (this.canMove(by)) await this.moveTo((buttonAt >= 0 ? buttonAt : mapAt) + by);
  };

  /** Moves what is chosen to another place in its list. */
  readonly moveTo = async (to: number): Promise<void> => {
    if (!this.editable) return;
    sendTyped();
    const { buttonAt: button, here, map } = this;
    if (button >= 0) {
      const moved = await this.#did(() => messages.moveButton({ button, to }));
      if (moved && here === this.here) here.chosen = { button: to };
    } else if (map) {
      await this.#did(() => messages.moveMap({ map: map.name, to }));
    }
  };

  #sayUndo(said: string): void {
    const key = this.keyOf("undo");
    this.#shell.say(key ? t("mapSettings.undoes", { said, key }) : said);
  }

  /** Does something with a path that the core asks for (null), or the page where the core has no window. Null when nothing came of it. */
  async #asking<Answer>(
    question: { title: string; action: string },
    go: (path: string | null) => Promise<Answer | null>,
  ): Promise<Answer | null> {
    const { here } = this;
    sendTyped();
    try {
      const answer = await inSystemDialog(() => go(null));
      await this.data.caughtUp();
      return answer;
    } catch (error) {
      if (!isRefusal(error, "noDialogs")) {
        sayWhy(this.#shell, error);
        return null;
      }
    }
    const path = await new Promise<string | null>((resolve) => {
      here.question = {
        about: "path",
        ...question,
        answer: (path) => {
          here.question = null;
          resolve(path);
        },
      };
    });
    return path === null ? null : this.#edited(() => go(path));
  }
}

/** Whether two names are of one map: the game goes by no letter case. */
const isSame = (one: string, other: string): boolean => one.toLowerCase() === other.toLowerCase();
