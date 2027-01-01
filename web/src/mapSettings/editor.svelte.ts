import {
  type ChoiceList,
  errorText,
  FromMap,
  type Kind,
  type NewValue,
  part,
  type SettingSheet,
  type SheetView,
} from "../bridge/index.ts";
import type { CampaignData } from "../campaign/index.ts";
import { type Opened, type Shell, sendTyped, t } from "../controls/index.ts";
import { FieldPanel, type FieldsHost, type HasFields, type Sheet } from "../fields/index.ts";
import type { ObjectLists } from "../lists/index.ts";
import { settingParts } from "./parts.ts";
import { MapPlayers } from "./players.svelte.ts";
import {
  firstOf,
  groundOf,
  isOfCampaign,
  type Section,
  sectionLooks,
  sheetOf,
  technologyOf,
} from "./sections.ts";
import { Technology } from "./technology.svelte.ts";

const messages = part("mapSettings");

/** The tab of the map's settings in the window of the settings. */
export const tabId = "mapSettings";

/** The editor of the map's settings: the section that shows, and what is in it. */
export class MapSettingsEditor implements FieldsHost {
  readonly lists: ObjectLists;
  /** The settings of a section that are single values. */
  readonly panel: FieldPanel;
  readonly players: MapPlayers;
  readonly technology: Technology;
  readonly #shell: Shell;
  readonly #sheets: FromMap<{ sheet: SettingSheet }, SheetView>;
  readonly #campaign: CampaignData;

  /** Whether the settings are a map's or a campaign's. */
  readonly opened: Opened = $derived.by(() =>
    this.#shell.map?.info.isCampaign ? "campaign" : "map",
  );

  /** What the user picked last, of a map's settings and of a campaign's. */
  #picked = $state.raw<Partial<Record<Opened, Section>>>({});
  /** What shows. */
  readonly section: Section = $derived.by(() => this.#picked[this.opened] ?? firstOf(this.opened));

  /** The group of settings that shows; null for a table. */
  readonly sheet: Sheet | null = $derived.by(() => sheetOf(this.section));

  /** Its settings; null until they are there. */
  readonly view: SheetView | null = $derived.by(() => {
    const { sheet } = this;
    if (!sheet) return null;
    return isOfCampaign(sheet) ? this.#campaign.sheet(sheet) : this.#sheets.get({ sheet });
  });

  /** The settings as the fields have them. */
  readonly object: HasFields | null = $derived.by(() => {
    const { sheet, view } = this;
    if (!sheet || !view) return null;
    const { name } = sectionLooks[sheet];
    return { kind: sheet, id: sheet, name, readOnly: view.readOnly, fields: view.fields };
  });

  constructor(shell: Shell, lists: ObjectLists, campaign: CampaignData) {
    this.#shell = shell;
    this.#campaign = campaign;
    this.lists = lists;
    this.#sheets = new FromMap(shell, settingParts, messages.sheet);
    this.panel = new FieldPanel(shell, lists, this);
    this.players = new MapPlayers(shell);
    this.technology = new Technology(shell, lists, this);
  }

  /** What the settings are called. */
  get title(): string {
    return this.opened === "campaign" ? t("mapSettings.campaignTitle") : t("mapSettings.title");
  }

  /** Why what shows cannot be shown; "" when it can. */
  get problem(): string {
    const { sheet, section } = this;
    if (sheet)
      return isOfCampaign(sheet) ? this.#campaign.problem : this.#sheets.problem({ sheet });
    // Those of the ground say it themselves.
    if (groundOf(section)) return "";
    return technologyOf(section) ? this.technology.problem : this.players.problem;
  }

  choices(name: string): ChoiceList | undefined {
    return this.view?.choices[name];
  }

  /** Sets settings of a group as one edit. Gives why it was refused, or null once the page has the new values. */
  async setOf({ kind }: Pick<HasFields, "kind">, values: NewValue[]): Promise<string | null> {
    const sheet = kind as Sheet;
    try {
      if (isOfCampaign(sheet)) await this.#campaign.set(values);
      else {
        await messages.set({ sheet, values });
        await this.#sheets.caughtUp({ sheet });
      }
      return null;
    } catch (error) {
      return errorText(error);
    }
  }

  /** Whether something of the section that shows can be put back. */
  get canReset(): boolean {
    const kind = technologyOf(this.section);
    if (kind) return this.technology.editable && this.technology.isCustom(kind);
    return this.view?.readOnly === null && this.view.fields.some(({ changed }) => changed);
  }

  /** Puts all of the section that shows back to the standard. An undo brings it back. */
  readonly reset = async (): Promise<void> => {
    if (!this.canReset) return;
    sendTyped();
    const { sheet, section } = this;
    const kind = technologyOf(section);
    try {
      if (kind) await messages.resetTechnology({ kind });
      else if (sheet && isOfCampaign(sheet)) {
        const changed = this.view?.fields.filter((field) => field.changed) ?? [];
        await this.#campaign.set(changed.map(({ id }) => ({ field: id, level: 0, value: null })));
      } else if (sheet) {
        await messages.reset({ sheet });
        await this.#sheets.caughtUp({ sheet });
      }
      const said = t("mapSettings.wasReset", { name: sectionLooks[section].name });
      const key = this.#shell.keyOf("undo");
      this.#shell.say(key ? t("mapSettings.undoes", { said, key }) : said);
    } catch (error) {
      this.#shell.say(errorText(error), { warn: true });
    }
  };

  /** Goes to an object, on its page. */
  open(kind: Kind, id: string): void {
    this.#shell.showSettings(null);
    this.#shell.showObject?.(kind, id);
  }

  /** Has the user type what the section is filtered by. */
  readonly filter = (): void => {
    if (technologyOf(this.section)) this.technology.asksFilter = true;
    else this.panel.focusFilter();
  };

  /** Whether the section has something to filter. */
  get canFilter(): boolean {
    return this.sheet !== null || technologyOf(this.section) !== null;
  }

  // What shows.

  /** Shows a section. */
  readonly show = (section: Section): void => {
    if (section === this.section) return;
    // What is typed is for the section that shows still.
    sendTyped();
    this.#picked = { ...this.#picked, [this.opened]: section };
    // A name that was looked for in one is seldom in the next.
    this.panel.filter = "";
    this.technology.filter = "";
  };

  /** Opens the settings on the section that showed last. */
  readonly openTab = (): void => this.#shell.showSettings(tabId);

  /** Opens the settings on a section. */
  readonly openOn = (section: Section): void => {
    this.show(section);
    this.openTab();
  };
}
