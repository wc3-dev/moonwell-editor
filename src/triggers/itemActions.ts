import {
  errorText,
  part,
  type TreeItem,
  type TriggerItemKind,
  type TriggerOptions,
  type TriggerView,
  type VariableInput,
} from "../bridge/index.ts";
import { Underway } from "../controls/index.ts";
import { settings } from "../settings/index.ts";
import type { TriggerEditor } from "./editor.svelte.ts";

const messages = part("triggers");

/** What of a trigger is on or off. */
export type Switch = "enabled" | "initiallyOn" | "runOnInit";

/** What the user does with the items of the tree: the categories, triggers, scripts, comments and variables. */
export class ItemActions {
  readonly #editor: TriggerEditor;
  /** The new names on their way to the core, by the item's id. */
  readonly #names = new Map<number, Underway<string>>();
  /** What is being switched, by the trigger's id and which switch it is. */
  readonly #switches = new Map<string, Underway<boolean>>();

  constructor(editor: TriggerEditor) {
    this.#editor = editor;
  }

  /** What a rename and a delete act on: what is selected, but never the map; null for nothing. */
  get named(): TreeItem | null {
    const { item, readOnly } = this.#editor;
    return readOnly || item?.kind === "root" ? null : item;
  }

  /** Makes a new item in the category selected, or beside the item selected, and selects it. */
  readonly add = async (kind: TriggerItemKind): Promise<void> => {
    const { item } = this.#editor;
    if (!item) return;
    const holds = item.kind === "category" || item.kind === "root";
    const parent = holds ? item.id : (item.parent ?? 0);
    const making =
      kind === "variable"
        ? messages.addVariable({ parent, variable: this.#newVariable() })
        : messages.add({ kind, parent });
    const adding = making.then(this.#anew);
    if (await this.#editor.edit(adding)) this.#editor.select(await adding);
  };

  /** Lets go of what is kept here of an item whose making was undone: the core gives its id to a new one. */
  readonly #anew = (id: number): number => {
    const { here } = this.#editor;
    // The new one is selected as any other, with nothing open of the old.
    if (here.selected === id) here.selected = null;
    delete here.toggled[id];
    this.#editor.scripts.forget(id);
    return id;
  };

  /** A whole number, with the first free name. */
  #newVariable(): VariableInput {
    const items = this.#editor.tree?.items ?? [];
    const taken = new Set(items.map(({ name }) => name.toLowerCase()));
    let number = 1;
    const name = () => `Variable_${String(number).padStart(3, "0")}`;
    while (taken.has(name().toLowerCase())) number++;
    return { name: name(), type: "integer", isArray: false, size: 1, initial: "" };
  }

  /**
   * Has the name of an item typed, where the user is. The tree shows it then, whatever was folded away, closed or filtered
   * out.
   */
  startRename(item: TreeItem): void {
    const { here } = this.#editor;
    if (here.zone === "tree") {
      this.#editor.unfoldContents();
      this.#editor.select(item.id);
      if (!this.#editor.rows.some((row) => row.item.id === item.id)) here.filter = "";
    }
    here.renaming = { id: item.id, zone: here.zone };
  }

  /** The name that an item was given last, which the map may not have yet. */
  readonly nameOf = ({ id, name }: TreeItem): string => {
    const { now } = this.#editor.variable;
    return now?.id === id ? now.name : (this.#names.get(id)?.last(name) ?? name);
  };

  /** Gives the item renamed the name typed; null when the user gave it up. */
  async renamed(id: number, name: string | null): Promise<void> {
    if (this.#editor.here.renaming?.id !== id) return;
    this.#editor.here.renaming = null;
    const typed = name?.trim();
    const item = this.#editor.itemOf(id);
    if (!typed || (item && typed === this.nameOf(item))) return;
    // Each change of a variable has its name with it, so those on their way have to know this one.
    if (this.#editor.cardOf(id)?.variable) await this.#editor.variable.set(id, { name: typed });
    else {
      const names = this.#names.get(id) ?? new Underway<string>();
      this.#names.set(id, names);
      await names.send(typed, (name) => this.#editor.edit(messages.rename({ id, name })));
      if (!names.any) this.#names.delete(id);
    }
  }

  /** Asks whether to delete an item, unless the settings have it ask nothing. */
  async askDelete(item: TreeItem): Promise<void> {
    if (!settings.confirm) return this.delete(item);
    const { here } = this.#editor;
    try {
      const emptied = await messages.emptiedByDelete({ id: item.id });
      here.deleting = { item, emptied };
    } catch (error) {
      this.#editor.warn(errorText(error));
    }
  }

  async delete({ id }: TreeItem): Promise<void> {
    this.#editor.here.deleting = null;
    await this.#editor.edit(messages.delete({ id }));
  }

  /** Moves an item to a place of a category, which opens. */
  async move(id: number, parent: number, index: number): Promise<void> {
    this.#editor.here.toggled[parent] = true;
    await this.#editor.edit(messages.move({ id, parent, index }));
  }

  /** Switches something of a trigger or a script, by what it was set to last. */
  async turn({ id, ...trigger }: TriggerView, option: Switch): Promise<void> {
    const key = `${id} ${option}`;
    const switches = this.#switches.get(key) ?? new Underway<boolean>();
    this.#switches.set(key, switches);
    await switches.send(!switches.last(trigger[option]), (on) =>
      this.setOptions(id, { [option]: on }),
    );
    if (!switches.any) this.#switches.delete(key);
  }

  setOptions(id: number, options: TriggerOptions): Promise<boolean> {
    return this.#editor.edit(messages.setOptions({ id, options }));
  }

  /** Changes the comment on the map's own script. */
  setComment(comment: string): Promise<boolean> {
    return this.#editor.edit(messages.setHeader({ comment }));
  }
}
