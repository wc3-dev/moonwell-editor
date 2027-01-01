import { tick } from "svelte";
import {
  type ChoiceList,
  type FieldView,
  FromMap,
  type Kind,
  type NewValue,
  objectRules,
  part,
  type SettingSheet,
} from "../bridge/index.ts";
import {
  copyText,
  type MenuPlace,
  type Notice,
  type OpenMenu,
  type Shell,
  t,
} from "../controls/index.ts";
import type { ObjectLists } from "../lists/index.ts";
import { Folding } from "../values/index.ts";
import { fits, pasted, settable } from "./clip.ts";
import { rangeOf, rangeText, totalsOf } from "./dice.ts";
import { favourites, switchFavourite } from "./favourites.ts";
import {
  type Category,
  categoriesOf,
  favouriteIdOf,
  favouritesKey,
  favouritesOf,
  fieldsOf,
  holds,
  type Item,
  isChanged,
  isTotal,
  kept,
  keyOf,
} from "./rows.ts";
import { FieldValues } from "./values.ts";

/** A group of settings: a map's, or one of a campaign's own. */
export type Sheet = SettingSheet | CampaignSheet;
export type CampaignSheet = "campaignDescription" | "campaignScreen";

/**
 * What has fields: an object of the map, or a group of its settings, which has no other id than what it is. An object is one as
 * the core gives it.
 */
export type HasFields = {
  kind: Kind | Sheet;
  id: string;
  /** What the user knows it by. */
  name: string;
  /** Why it cannot be edited; null when it can. */
  readOnly: string | null;
  fields: FieldView[];
};

/** An object, or a group of settings, by its kind and id. */
type Named = Pick<HasFields, "kind" | "id">;

/** A value for a field; null for its standard. */
type FieldValue = { field: FieldView; value: string | null };

/** What the fields need of the page they are on. */
export type FieldsHost = {
  /** The object whose fields show, as the graphics mode has it, or the settings; null for none. */
  readonly object: HasFields | null;
  /** The lists that its fields' values are from which the game's data does not have; undefined for any other. */
  choices?(name: string): ChoiceList | undefined;
  /** Sets fields of an object as one edit. Gives why it was refused, or null once the object has the values. */
  setOf(object: Named, values: NewValue[]): Promise<string | null>;
  /** Shows another object. */
  open(kind: Kind, id: string): void;
};

/**
 * The fields of the object that shows: which of them the user sees, the one selected, and what is done with them. What the
 * user has narrowed, closed and opened stays from object to object.
 */
export class FieldPanel {
  readonly lists: ObjectLists;
  readonly values: FieldValues;
  readonly #shell: Shell;
  readonly #host: FieldsHost;

  /** Only what holds this text shows. */
  filter = $state("");
  changedOnly = $state(false);
  /** Whether each field shows its id. */
  showIds = $state(false);
  menu = $state.raw<OpenMenu | null>(null);
  /** The page's elements the panel moves the focus to. */
  filterBox = $state.raw<HTMLInputElement | undefined>();
  list = $state.raw<HTMLElement | undefined>();

  /** Which categories are open. */
  readonly folding = new Folding();

  // The categories the user hid, by kind, as each has its own, and the totals whose dice show.
  #hidden = $state<Partial<Record<HasFields["kind"], string[]>>>({});
  #open = $state<Record<string, boolean>>({});
  /** How far the fields were scrolled last, and of which object they were. */
  #scrolled = { object: "", top: 0 };
  #selected = $state.raw<{ object: string; key: string } | null>(null);
  /** What was copied last, from whichever object. */
  #copied = $state.raw<Item | null>(null);
  /** The values on their way to the core, each edit's with the object that it is of. */
  #sent: { object: string; values: FieldValue[] }[] = [];

  readonly #all = $derived.by(() => {
    const { object } = this;
    return object ? categoriesOf(object.fields, !objectKindOf(object)) : [];
  });

  readonly #favourites = $derived.by(() => (this.object ? favourites(this.object.kind) : []));

  /** Every category of the object, with the favourites first. */
  readonly everyCategory: Category[] = $derived.by(() => withFirst(this.#all, this.#favourites));

  /** The categories that show, with the rows the filter leaves. */
  readonly categories: Category[] = $derived.by(() => {
    const matching = kept(
      this.#all,
      (row) =>
        (!this.changedOnly || row.items.some(isChanged)) &&
        (!this.filter.trim() || holds(row, this.filter, (field) => this.values.textOf(field))),
    );
    return withFirst(matching, this.#favourites).filter(({ key }) => !this.isHidden(key));
  });

  /** The item selected; null for none. */
  readonly selected: Item | null = $derived.by(() => {
    const object = this.object;
    if (!object || this.#selected?.object !== objectKey(object)) return null;
    const { key } = this.#selected;
    const items: Item[] = [...totalsOf(object.fields), ...object.fields];
    return items.find((item) => keyOf(item) === key) ?? null;
  });

  constructor(shell: Shell, lists: ObjectLists, host: FieldsHost) {
    this.#shell = shell;
    this.#host = host;
    this.lists = lists;
    const choices = new FromMap(shell, [], () => part("gameData").choices());
    // The rows follow the lists of choices, and not every change of the map.
    const all = $derived(choices.get({}));
    this.values = new FieldValues(
      (name) => host.choices?.(name) ?? all?.[name],
      lists,
      () => this.kind === null,
    );
  }

  get object(): HasFields | null {
    return this.#host.object;
  }

  /** The kind of the object; null for settings. */
  get kind(): Kind | null {
    return this.object && objectKindOf(this.object);
  }

  get editable(): boolean {
    return this.object?.readOnly === null;
  }

  /** The icons the objects of the kind have, in the order of the tree. */
  get kindIcons(): string[] {
    const all = this.kind ? (this.lists.of(this.kind) ?? []) : [];
    return [...new Set(all.map(({ icon }) => icon).filter(Boolean))];
  }

  // Which of the fields show.

  isHidden(category: string): boolean {
    return this.object !== null && !!this.#hidden[this.object.kind]?.includes(category);
  }

  switchHidden(category: string): void {
    if (!this.object) return;
    const { kind } = this.object;
    const hidden = this.#hidden[kind] ?? [];
    this.#hidden[kind] = hidden.includes(category)
      ? hidden.filter((each) => each !== category)
      : [...hidden, category];
  }

  /** How many of the object's categories the user hid. */
  get hiddenCount(): number {
    return this.everyCategory.filter(({ key }) => this.isHidden(key)).length;
  }

  /** Whether the user sees fewer fields than there are. */
  get narrowed(): boolean {
    return this.filter !== "" || this.changedOnly || this.hiddenCount > 0;
  }

  readonly clearFilters = (): void => {
    this.filter = "";
    this.changedOnly = false;
    if (this.object) this.#hidden[this.object.kind] = [];
  };

  readonly closeAll = (): void => {
    for (const { key } of this.categories) this.folding.set(key, false);
  };

  readonly openAll = (): void => {
    this.folding.openAll();
  };

  /** Whether a total shows the dice it is rolled from. At first none does (mdlsvensson, 2026-10-28). */
  showsDice(id: string): boolean {
    return this.#open[id] ?? false;
  }

  switchDice(id: string): void {
    this.#open[id] = !this.showsDice(id);
  }

  isFavourite(id: string): boolean {
    return this.#favourites.includes(id);
  }

  #switchFavourite(id: string): void {
    if (!this.object) return;
    const { kind } = this.object;
    switchFavourite(kind, id);
    // Without any there is no eye to show them with, so the next one shows.
    if (favourites(kind).length === 0 && this.isHidden(favouritesKey)) {
      this.switchHidden(favouritesKey);
    }
  }

  /** Whether a row of a category is only shown there: a favourite is edited among the favourites (mdlsvensson, 2026-11-02). */
  standsAside(category: string, id: string): boolean {
    return category !== favouritesKey && this.isFavourite(id) && !this.isHidden(favouritesKey);
  }

  // How far they are scrolled.

  /** For the list, as it scrolls: it goes with the page. */
  readonly keepScroll = (): void => {
    const { list, object } = this;
    if (list && object) this.#scrolled = { object: objectKey(object), top: list.scrollTop };
  };

  /** How far the fields of an object were scrolled, when they were the last to show. */
  scrolledOf(object: Named): number | undefined {
    return this.#scrolled.object === objectKey(object) ? this.#scrolled.top : undefined;
  }

  // What is selected.

  select(item: Item): void {
    if (this.object) this.#selected = { object: objectKey(this.object), key: keyOf(item) };
  }

  isSelected(item: Item): boolean {
    return this.selected !== null && keyOf(this.selected) === keyOf(item);
  }

  /** Puts the cursor in a field's editor. One that a filter or its closed category hides shows first. */
  async focus(field: FieldView): Promise<void> {
    const find = () => this.list?.querySelector<HTMLElement>(`[data-field="${keyOf(field)}"]`);
    // A table of many levels always has the one selected.
    this.select(field);
    await tick();
    if (!find()) {
      this.clearFilters();
      this.folding.set(this.isFavourite(field.id) ? favouritesKey : field.category, true);
      await tick();
    }
    const box = find();
    box?.focus();
    if (box instanceof HTMLInputElement || box instanceof HTMLTextAreaElement) box.select();
  }

  readonly focusFilter = (): void => {
    this.filterBox?.focus();
    this.filterBox?.select();
  };

  // What is done with them.

  open(kind: Kind, id: string): void {
    this.#host.open(kind, id);
  }

  /**
   * Sets fields as one edit. Gives why it was refused, or null once the fields have the values.
   * @param object The one that they are of. A box that sends as it goes says so, as another one can show by then.
   */
  async set(values: FieldValue[], object: Named | null = this.object): Promise<string | null> {
    if (!object) return null;
    const edit = { object: objectKey(object), values };
    this.#sent.push(edit);
    const given = values.map(({ field, value }) => ({
      field: field.id,
      level: field.level,
      value,
    }));
    try {
      return await this.#host.setOf(object, given);
    } finally {
      this.#sent = this.#sent.filter((each) => each !== edit);
    }
  }

  /** The values on their way to a field of an object, the last at the end. */
  #sentTo(field: FieldView, of: Named | null): FieldValue[] {
    const key = of && objectKey(of);
    return this.#sent
      .filter(({ object }) => object === key)
      .flatMap(({ values }) => values.filter((each) => keyOf(each.field) === keyOf(field)));
  }

  /** The value that a field of the object that shows gets, which it does not show before the core has answered. */
  newest(field: FieldView): string {
    const last = this.#sentTo(field, this.object).at(-1);
    return last ? (last.value ?? field.base) : field.value;
  }

  /** Whether an item gets other values than it shows, or some of it does. */
  isSetting(item: Item, object: Named | null = this.object): boolean {
    return fieldsOf(item).some((field) => this.#sentTo(field, object).length > 0);
  }

  /** Puts what the map changes of an item back to the standard. */
  reset(item: Item): Promise<string | null> {
    const changed = fieldsOf(item).filter((field) => field.changed);
    return this.set(changed.map((field) => ({ field, value: null })));
  }

  /** Whether the item selected has something to put back. */
  get canReset(): boolean {
    return this.editable && this.selected !== null && isChanged(this.selected);
  }

  /** Puts the item selected back to the standard, and says why when that was refused. */
  readonly resetSelected = async (): Promise<void> => {
    const refused = this.selected && (await this.reset(this.selected));
    if (refused) this.#say(refused, { warn: true });
  };

  /** Copies the value of an item, for `paste` and as a text for other programs. There is no cut. */
  copy(item: Item): void {
    this.#copied = item;
    void copyText(
      isTotal(item) ? rangeText(rangeOf(item)) : (settable(item, this.values.listOf(item)) ?? ""),
    );
    const key = this.#shell.keyOf("paste");
    const field = nameOf(item);
    this.#say(key ? t("fields.copied", { field, key }) : t("fields.copiedOnly", { field }));
  }

  async paste(into: Item): Promise<void> {
    const from = this.#copied;
    const readOnly = this.object?.readOnly ?? null;
    if (!from) return this.#say(t("fields.nothingCopied"));
    if (readOnly !== null) {
      return this.#say(t("details.readOnly", { reason: readOnly }), { warn: true });
    }
    const names = { from: from.label, to: into.label };
    if (!this.#fits(from, into)) return this.#say(t("fields.doesNotFit", names), { warn: true });
    const values = pasted(from, into, this.#listOf(from), this.isSetting(into));
    const refused = values.length === 0 ? null : await this.set(values);
    this.#say(refused ?? t("fields.pasted", names), { warn: refused !== null });
  }

  #fits(from: Item, into: Item): boolean {
    return fits(from, into, this.#listOf(from));
  }

  #listOf(item: Item): ChoiceList | undefined {
    return isTotal(item) ? undefined : this.values.listOf(item);
  }

  /** Says why a value of an object was refused whose box is gone, and with it what was typed. */
  sayRefused(object: string, problem: string): void {
    this.#say(t("fields.refusedFor", { object, problem }), { warn: true });
  }

  async #copyName({ label }: Item): Promise<void> {
    if (await copyText(label)) this.#say(t("notice.copiedName", { name: label }));
    else this.#say(t("notice.notCopied"), { warn: true });
  }

  /** Opens the menu of an item, which selects it. */
  showMenu(item: Item, at: MenuPlace): void {
    this.select(item);
    const from = this.#copied;
    const id = favouriteIdOf(item, this.object?.fields ?? []);
    // The menu takes the cursor from the item's box, which only then sends what is typed: the item has another value by the
    // time an entry is picked.
    const panel = this;
    const now = () => panel.selected ?? item;
    // Another object can come while the menu is open. What was copied is not for that.
    const { object } = this;
    const shows = () => panel.object?.kind === object?.kind && panel.object?.id === object?.id;
    this.menu = {
      at,
      items: [
        { name: t("menu.copy"), note: this.#shell.keyOf("copy"), run: () => this.copy(now()) },
        { name: t("menu.copyName"), run: () => this.#copyName(item) },
        {
          name: from ? t("menu.pasteNamed", { name: from.label }) : t("menu.paste"),
          note: this.#shell.keyOf("paste"),
          get off() {
            return !from || !shows() || !panel.editable || !panel.#fits(from, now());
          },
          run: () => this.paste(now()),
        },
        "line",
        {
          name: t("fields.reset"),
          note: this.#shell.keyOf("resetField"),
          get off() {
            return !panel.canReset;
          },
          run: this.resetSelected,
        },
        "line",
        {
          name: this.isFavourite(id) ? t("fields.unfavourite") : t("fields.favourite"),
          run: () => this.#switchFavourite(id),
        },
      ],
    };
  }

  #say(text: string, notice?: Notice): void {
    this.#shell.say(text, notice);
  }
}

const objectKey = ({ kind, id }: Named): string => `${kind}:${id}`;

const objectKindOf = ({ kind }: Named): Kind | null =>
  objectRules.kinds.find((each) => each === kind) ?? null;

/** What an item is called, with its level. */
export const nameOf = (item: Item): string =>
  isTotal(item) || item.level === 0
    ? item.label
    : t("fields.atLevel", { field: item.label, level: item.level });

function withFirst(categories: Category[], favourites: string[]): Category[] {
  const first = favouritesOf(categories, favourites);
  return first ? [first, ...categories] : categories;
}
