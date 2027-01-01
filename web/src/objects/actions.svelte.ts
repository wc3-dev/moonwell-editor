import {
  errorText,
  type Kind,
  type NewValue,
  type ObjectView,
  objectRules,
  part,
} from "../bridge/index.ts";
import {
  copyText,
  type MenuItem,
  type Notice,
  type Shell,
  sayWhy,
  t,
  tCount,
} from "../controls/index.ts";
import type { ObjectLists } from "../lists/index.ts";
import { settings } from "../settings/index.ts";
import { hasTooltip } from "../tooltips/index.ts";

const messages = part("objects");

/** An object by its kind and id. */
export type Asked = { kind: Kind; id: string };

/** The same, with what it was called then. */
type Named = Asked & { name: string };

/** An object about to be made, which the user gives an id. */
export type Making = {
  /** What it is made from: based on this, or a copy of it. */
  from: Named;
  copies: boolean;
  /** The next free id; "" when the core could not say. */
  id: string;
  /** Why it could not; "" when it could. */
  problem: string;
};

/** What the actions need of the object editor. */
export type ObjectsHost = {
  /** The kind whose tree shows, and the id of the object picked in it, also of one that cannot be shown; null for none. */
  readonly kind: Kind;
  readonly id: string | null;
  /** The object picked, which shows once it is there; null for none. */
  readonly picked: Asked | null;
  open(kind: Kind, id: string): void;
  /** An object as the map has it now, when the page has it so; null when it has to be read. */
  now(kind: Kind, id: string): ObjectView | null;
  read(kind: Kind, id: string): Promise<ObjectView>;
  setOf(object: Asked, values: NewValue[]): Promise<string | null>;
};

const typedId = new RegExp(objectRules.id);

type Dialog = {
  /** The object whose id it asks for. */
  making?: Making;
  /** The one it asks whether to delete. */
  deleting?: Named;
  /** The one whose tooltip it edits. */
  tooltip?: Asked;
};

/** What the user does with whole objects: making, copying, renaming, resetting and deleting them. */
export class ObjectActions {
  // The dialog that is open, in the map it was opened in.
  #dialog = $state.raw<Dialog & { map: number }>({ map: 0 });
  /** The id of the object renamed in the tree; null for none. */
  renaming = $state.raw<string | null>(null);

  // Ids repeat from map to map, so a copy is pasted only in the map it is of.
  #copied = $state.raw<(Named & { map: number }) | null>(null);
  /** Whether the object copied was in its list since. */
  #seen = false;

  readonly #shell: Shell;
  readonly #lists: ObjectLists;
  readonly #host: ObjectsHost;

  constructor(shell: Shell, lists: ObjectLists, host: ObjectsHost) {
    this.#shell = shell;
    this.#lists = lists;
    this.#host = host;
  }

  /** The dialog that is open. Another map has none. */
  get dialog(): Dialog {
    return this.#dialog.map === this.#shell.map?.id ? this.#dialog : {};
  }

  #ask(dialog: Dialog): void {
    this.#dialog = { ...dialog, map: this.#shell.map?.id ?? 0 };
  }

  readonly closeDialog = (): void => {
    this.#dialog = { map: 0 };
  };

  /** The object copied, which a paste makes a new one of. There is no cut: a paste never takes away what was copied. */
  get copied(): Named | null {
    const { map } = this.#shell;
    return map && this.#copied?.map === map.id ? this.#copied : null;
  }

  #say(text: string, notice?: Notice): void {
    this.#shell.say(text, notice);
  }

  #named(kind: Kind, id: string): Named {
    return { kind, id, name: this.#lists.find(kind, id)?.name ?? id };
  }

  /**
   * Does something with an object that can be edited, at once when the page has it: a name still in its box is then sent ahead
   * of the save that asks for it. What is in the way, or goes wrong, is said.
   */
  async #edit(kind: Kind, id: string, act: (object: ObjectView) => unknown): Promise<void> {
    try {
      const object = this.#host.now(kind, id) ?? (await this.#host.read(kind, id));
      if (object.readOnly === null) await act(object);
      else this.#say(t("details.readOnly", { reason: object.readOnly }), { warn: true });
    } catch (error) {
      sayWhy(this.#shell, error);
    }
  }

  /** The same with the object picked, if there is one. */
  #editPicked(act: (object: ObjectView) => unknown): Promise<void> | undefined {
    const { picked } = this.#host;
    return picked ? this.#edit(picked.kind, picked.id, act) : undefined;
  }

  // A new object.

  async #askId(from: Named, copies: boolean): Promise<void> {
    let [id, problem] = ["", ""];
    try {
      id = await messages.nextId({ kind: from.kind, id: from.id });
    } catch (error) {
      problem = errorText(error);
    }
    this.#ask({ making: { from, copies, id, problem } });
  }

  /** Asks for the id of a new object, based on the one picked or, when that is the map's own, on its base. */
  readonly startNew = async (): Promise<void> => {
    if (!this.#host.picked) return this.#say(t("objects.pickBase"));
    await this.#editPicked(({ kind, id, baseId }) =>
      this.#askId(this.#named(kind, baseId ?? id), false),
    );
  };

  /** Asks for the id of a copy of the object copied. */
  readonly paste = async (): Promise<void> => {
    const { copied } = this;
    if (copied) await this.#askId(copied, true);
    else this.#say(t("objects.nothingCopied"));
  };

  /**
   * Why an id cannot be a new object's, as it is typed; "" when it can. None at all is the next free one. The core has the last
   * word: the lists do not have every object of the game.
   */
  idProblem(kind: Kind, typed: string): string {
    const id = typed.trim();
    if (id === "") return "";
    if (!typedId.test(id)) return t("newObject.badId");
    const kinds = objectRules.sharedIds.includes(kind) ? objectRules.sharedIds : [kind];
    const taken = kinds.map((each) => this.#lists.find(each, id)).find(Boolean);
    return taken ? t("newObject.taken", { id, name: taken.name || id }) : "";
  }

  /** Makes the object asked for with an id, and shows it. Gives why it was refused, or null. */
  async make({ from, copies }: Making, typed: string): Promise<string | null> {
    const { kind } = from;
    const wanted = typed.trim() || null;
    try {
      const id = copies
        ? await messages.copy({ kind, from: from.id, id: wanted })
        : await messages.create({ kind, baseId: from.id, id: wanted });
      this.closeDialog();
      this.#host.open(kind, id);
      const names = { name: from.name, from: from.id, id };
      this.#say(copies ? t("objects.pasted", names) : t("objects.made", names));
      return null;
    } catch (error) {
      return errorText(error);
    }
  }

  // Copies.

  copy(kind: Kind, id: string): void {
    const { map } = this.#shell;
    if (!map) return;
    this.#copied = { ...this.#named(kind, id), map: map.id };
    this.#seen = false;
    const { name } = this.#copied;
    const key = this.#shell.keyOf("paste");
    this.#say(key ? t("objects.copied", { name, id, key }) : t("objects.copiedOnly", { name, id }));
  }

  /** Lets go of what was copied once the map has it no more: a new object can get its id. */
  readonly forgetGone = (): void => {
    const { copied } = this;
    if (!copied || !this.#lists.of(copied.kind)) return;
    if (this.#lists.find(copied.kind, copied.id)) this.#seen = true;
    else if (this.#seen) this.#copied = null;
  };

  /** Makes a copy of the map's own object that is picked at once, with the next free id. */
  readonly copyNow = async (): Promise<void> => {
    await this.#editPicked(async ({ kind, id: from, name, baseId }) => {
      if (baseId === null) return this.#say(t("objects.onlyOwnCopied"));
      const id = await messages.copy({ kind, from, id: null });
      this.#host.open(kind, id);
      this.#say(t("objects.copiedTo", { name, from, id }));
    });
  };

  async #copyName(name: string): Promise<void> {
    if (await copyText(name)) this.#say(t("notice.copiedName", { name }));
    else this.#say(t("notice.notCopied"), { warn: true });
  }

  // Deleting.

  /** Asks whether to delete the object picked, unless the settings have it ask nothing. */
  readonly askDelete = async (): Promise<void> => {
    await this.#editPicked(({ kind, id, name, baseId }) => {
      if (baseId === null) return this.#say(t("objects.onlyOwnDeleted"));
      if (!settings.confirm) return this.delete({ kind, id, name });
      this.#ask({ deleting: { kind, id, name } });
    });
  };

  /** Deletes an object, and shows its base when it was the one picked, and the user has not picked another meanwhile. */
  readonly delete = async ({ kind, id, name }: Named): Promise<void> => {
    this.closeDialog();
    const { picked } = this.#host;
    const isPicked = picked?.kind === kind && picked.id === id;
    await this.#edit(kind, id, async ({ baseId }) => {
      await messages.delete({ kind, id });
      const { copied } = this;
      if (copied?.kind === kind && copied.id === id) this.#copied = null;
      // The game may not have the base, as in a map that another tool made.
      const lost = baseId !== null && this.#lists.of(kind) && !this.#lists.find(kind, baseId);
      const host = this.#host;
      const stays = isPicked && host.kind === kind && (host.id === id || host.id === baseId);
      if (stays && baseId !== null && !lost) host.open(kind, baseId);
      const key = this.#shell.keyOf("undo");
      this.#say(
        key ? t("objects.deleted", { name, id, key }) : t("objects.deletedOnly", { name, id }),
      );
    });
  };

  // Changes.

  /**
   * Puts everything the map changes of an object back to its standard or its base, as one edit. The core does it, as the map can
   * have values of levels that the object does not show.
   */
  async #reset(kind: Kind, id: string): Promise<void> {
    await this.#edit(kind, id, async ({ name }) => {
      const fields = await messages.reset({ kind, id });
      if (fields === 0) this.#say(t("objects.nothingToReset", { name }));
      else this.#say(tCount("objects.reset", fields, { name }));
    });
  }

  /** Opens the editor of an object's tooltip. */
  editTooltip(kind: Kind, id: string): Promise<void> {
    return this.#edit(kind, id, () => this.#ask({ tooltip: { kind, id } }));
  }

  /** Opens a box for an object's name in its row of the tree. */
  #startRename(kind: Kind, id: string): Promise<void> {
    return this.#edit(kind, id, (object) => {
      if (nameField(object)) this.renaming = id;
    });
  }

  /** Gives the object renamed the name typed; null when the user gave it up. */
  async renamed(kind: Kind, id: string, name: string | null): Promise<void> {
    this.renaming = null;
    if (name === null) return;
    await this.#edit(kind, id, async (object) => {
      const field = nameField(object);
      if (!field || field.value === name) return;
      const { id, level } = field;
      const refused = await this.#host.setOf(object, [{ field: id, level, value: name }]);
      if (refused !== null) this.#say(refused, { warn: true });
    });
  }

  /** What the menu of an object in the tree offers, which is the one picked. */
  menuOf(kind: Kind, id: string): MenuItem[] {
    const { copied } = this;
    const entry = this.#lists.find(kind, id);
    const own = entry !== undefined && entry.baseId !== null;
    const keyOf = (command: string) => this.#shell.keyOf(command);
    return [
      { name: t("menu.copy"), note: keyOf("copy"), run: () => this.copy(kind, id) },
      { name: t("menu.copyName"), run: () => this.#copyName(entry?.name ?? id) },
      {
        name: copied ? t("menu.pasteNamed", { name: copied.name }) : t("menu.paste"),
        note: keyOf("paste"),
        off: copied?.kind !== kind,
        run: this.paste,
      },
      "line",
      { name: t("menu.rename"), run: () => this.#startRename(kind, id) },
      { name: t("menu.reset"), off: !entry?.changed && !own, run: () => this.#reset(kind, id) },
      {
        name: t("menu.editTooltip"),
        off: !hasTooltip(kind),
        run: () => this.editTooltip(kind, id),
      },
      "line",
      {
        name: own ? t("menu.newOfBase") : t("menu.newOfThis"),
        note: keyOf("newObject"),
        run: this.startNew,
      },
      {
        name: t("menu.delete"),
        note: keyOf("deleteObject"),
        off: !own,
        danger: true,
        run: this.askDelete,
      },
    ];
  }
}

/**
 * The field with an object's name, which some kinds have in one of two; undefined for an object without one. With a text in
 * both it is the one the core calls the object by: a buff's own editor name goes before the tooltip the game gives it.
 */
export function nameField({ kind, name, fields }: ObjectView) {
  const ids = objectRules.nameFields[kind] ?? [];
  const names = ids.flatMap((id) => fields.find((field) => field.id === id) ?? []);
  return names.find(({ value }) => value === name) ?? names.find(({ value }) => value) ?? names[0];
}
