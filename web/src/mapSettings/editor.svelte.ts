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
import { type Shell, sendTyped, t } from "../controls/index.ts";
import { FieldPanel, type FieldsHost, type HasFields } from "../fields/index.ts";
import type { ObjectLists } from "../lists/index.ts";
import { settingParts } from "./parts.ts";
import { MapPlayers } from "./players.svelte.ts";
import { type Section, sectionLooks, sheetOf, technologyOf } from "./sections.ts";
import { Technology } from "./technology.svelte.ts";

const messages = part("mapSettings");

/** The editor of the map's settings: their dialog, the section that shows, and what is in it. */
export class MapSettingsEditor implements FieldsHost {
  /** What shows. */
  section = $state.raw<Section>("description");
  /** Whether the user has the dialog open. */
  #asked = $state(false);
  readonly isOpen: boolean = $derived.by(() => this.#asked && this.#shell.map !== null);

  readonly lists: ObjectLists;
  /** The settings of a section that are single values. */
  readonly panel: FieldPanel;
  readonly players: MapPlayers;
  readonly technology: Technology;
  readonly #shell: Shell;
  readonly #sheets: FromMap<{ sheet: SettingSheet }, SheetView>;

  /** The group of settings that shows; null for a table. */
  readonly sheet: SettingSheet | null = $derived.by(() => sheetOf(this.section));

  /** Its settings; null until they are there. */
  readonly view: SheetView | null = $derived.by(() =>
    this.sheet ? this.#sheets.get({ sheet: this.sheet }) : null,
  );

  /** The settings as the fields have them. */
  readonly object: HasFields | null = $derived.by(() => {
    const { sheet, view } = this;
    if (!sheet || !view) return null;
    const { name } = sectionLooks[sheet];
    return { kind: sheet, id: sheet, name, readOnly: view.readOnly, fields: view.fields };
  });

  constructor(shell: Shell, lists: ObjectLists) {
    this.#shell = shell;
    this.lists = lists;
    this.#sheets = new FromMap(shell, settingParts, messages.sheet);
    this.panel = new FieldPanel(shell, lists, this);
    this.players = new MapPlayers(shell);
    this.technology = new Technology(shell, lists, this);
  }

  /** Why what shows cannot be shown; "" when it can. */
  get problem(): string {
    const { sheet, section } = this;
    if (sheet) return this.#sheets.problem({ sheet });
    return technologyOf(section) ? this.technology.problem : this.players.problem;
  }

  choices(name: string): ChoiceList | undefined {
    return this.view?.choices[name];
  }

  /** Sets settings of a group as one edit. Gives why it was refused, or null once the page has the new values. */
  async setOf({ kind }: Pick<HasFields, "kind">, values: NewValue[]): Promise<string | null> {
    const sheet = kind as SettingSheet;
    try {
      await messages.set({ sheet, values });
      await this.#sheets.caughtUp({ sheet });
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
      if (kind) await messages.useTechnology({ kind, custom: false });
      else if (sheet) {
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
    this.close();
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
    this.section = section;
    // A name that was looked for in one is seldom in the next.
    this.panel.filter = "";
    this.technology.filter = "";
  };

  /** Opens the dialog on a section. */
  readonly openOn = (section: Section): void => {
    this.show(section);
    this.#asked = true;
  };

  readonly close = (): void => {
    sendTyped();
    this.#asked = false;
  };
}
