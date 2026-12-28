import {
  errorText,
  part,
  type TreeItem,
  type TriggerItemKind,
  type TriggerOptions,
  type VariableInput,
} from "../bridge/index.ts";
import { settings } from "../settings/index.ts";
import type { TriggerEditor } from "./editor.svelte.ts";
import { actedOn } from "./tree.ts";

const messages = part("triggers");

/** What the user does with the items of the tree: the categories, triggers, scripts, comments and variables. */
export class ItemActions {
  readonly #editor: TriggerEditor;

  constructor(editor: TriggerEditor) {
    this.#editor = editor;
  }

  /** What a rename acts on, wherever the user is: what is selected, but never the map; null for nothing. */
  get named(): TreeItem | null {
    const { item, readOnly } = this.#editor;
    return readOnly || item?.kind === "root" ? null : item;
  }

  /** What a delete acts on, where the user is; null for nothing. */
  get acted(): TreeItem | null {
    return this.#editor.readOnly
      ? null
      : actedOn(this.#editor.item, this.#editor.here.zone, this.#editor.category);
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
    if (await this.#editor.edit(adding)) this.#editor.select(await adding, true);
  };

  /** Lets go of what is kept here of an item whose making was undone: the core gives its id to a new one. */
  readonly #anew = (id: number): number => {
    const { here } = this.#editor;
    const { toggled, commenting, views } = here;
    if (here.selected?.id === id) {
      // The new one is selected as any other, with nothing open of the old.
      here.selected = null;
      here.full = false;
    }
    delete toggled[id];
    delete commenting[id];
    views.delete(id);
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
   * Has the name of an item typed, where the user is, or in the tree for the category whose grid shows, as that has no card there. The
   * tree shows it then, whatever was folded away, closed or filtered out.
   */
  startRename(item: TreeItem): void {
    const { here } = this.#editor;
    if (item.id === this.#editor.category) here.zone = "tree";
    if (here.zone === "tree") {
      this.#editor.unfoldContents();
      this.#editor.select(item.id);
      if (!this.#editor.rows.some((row) => row.item.id === item.id)) here.filter = "";
    }
    here.renaming = { id: item.id, zone: here.zone };
  }

  /** Gives the item renamed the name typed; null when the user gave it up. */
  async renamed(id: number, name: string | null): Promise<void> {
    if (this.#editor.here.renaming?.id !== id) return;
    this.#editor.here.renaming = null;
    const typed = name?.trim();
    if (typed && typed !== this.#editor.itemOf(id)?.name)
      await this.#editor.edit(messages.rename({ id, name: typed }));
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

  setOptions(id: number, options: TriggerOptions): Promise<boolean> {
    return this.#editor.edit(messages.setOptions({ id, options }));
  }

  /** Changes the comment on the map's own script. */
  setComment(comment: string): Promise<boolean> {
    return this.#editor.edit(messages.setHeader({ comment }));
  }
}
