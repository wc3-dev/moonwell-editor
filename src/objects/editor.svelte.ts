import { tick, untrack } from "svelte";
import {
  errorText,
  FromMap,
  type Kind,
  type NewValue,
  type ObjectUser,
  type ObjectView,
  part,
} from "../bridge/index.ts";
import { type Place, type Shell, sendTyped, t } from "../controls/index.ts";
import { FieldPanel, type FieldsHost, inMode } from "../fields/index.ts";
import { kindLooks, type ObjectLists } from "../lists/index.ts";
import { Folding } from "../values/index.ts";
import { type Asked, nameField, ObjectActions } from "./actions.svelte.ts";

const messages = part("objects");

/** The object editor: a kind's tree, the object picked in it with its fields, and what is done with whole objects. */
export class ObjectEditor implements FieldsHost {
  /** The kind whose tree shows. */
  kind = $state.raw<Kind>("unit");
  /** What the tree is filtered by. */
  filter = $state("");
  /** Where the user is, which is where copy and paste go (mdlsvensson, 2026-10-27). */
  zone = $state.raw<"tree" | "fields">("tree");
  /** The level whose tooltip shows, beside the fields and in its editor. It stays from object to object. */
  level = $state(1);
  /** Which sections of the inspector are open, from object to object. The last two start closed (mdlsvensson, 2026-10-29). */
  readonly sections = new Folding(["uses", "users"]);
  /** The groups of the trees that the user opened or closed, by their keys. */
  toggled = $state<Record<string, boolean>>({});

  readonly lists: ObjectLists;
  readonly panel: FieldPanel;
  readonly actions: ObjectActions;
  readonly #shell: Shell;
  readonly #objects: FromMap<Asked, ObjectView>;
  readonly #users: FromMap<Asked, ObjectUser[]>;
  // The object last picked of each kind, and the number of the map they are in: another map starts with none.
  #picked = $state.raw<{ map: number; ids: Partial<Record<Kind, string>> }>({ map: 0, ids: {} });
  #last: ObjectView | null = null;
  /** What each object that showed is based on, by its kind and id. */
  readonly #bases = new Map<string, string | null>();

  readonly #ids = $derived.by(() =>
    this.#picked.map === this.#shell.map?.id ? this.#picked.ids : {},
  );

  /** The id of the object picked; null for none. */
  readonly id: string | null = $derived.by(() => this.#ids[this.kind] ?? null);

  /** Why the object picked cannot be shown; "" when it can. */
  readonly problem: string = $derived.by(() =>
    this.id === null ? "" : this.#objects.problem({ kind: this.kind, id: this.id }),
  );

  /** The object picked by its kind and id, which is what is done with whole objects done with; null for none that can be shown. */
  readonly picked: Asked | null = $derived.by(() =>
    this.id === null || this.problem ? null : { kind: this.kind, id: this.id },
  );

  /**
   * The object picked, as the graphics mode has it. Until it is there it is the one shown before, so the page does not blink.
   * Null for none.
   */
  readonly object: ObjectView | null = $derived.by(() => {
    if (this.id === null || this.problem) {
      this.#last = null;
      return null;
    }
    const object = this.#objects.get({ kind: this.kind, id: this.id });
    if (object) this.#last = inMode(object);
    return this.#last;
  });

  constructor(shell: Shell, lists: ObjectLists) {
    this.#shell = shell;
    this.lists = lists;
    this.#objects = new FromMap(shell, ["objects"], messages.object);
    this.#users = new FromMap(shell, ["objects"], messages.usedBy);
    this.panel = new FieldPanel(shell, lists, this);
    this.actions = new ObjectActions(shell, lists, this);
    // An undo takes an object away while another page shows too, so these go on as long as this editor does.
    $effect.root(() => {
      $effect(this.#leaveGone);
      $effect(this.actions.forgetGone);
    });
  }

  /** Shows the base of the object picked once an undo or a redo has taken that away, as after a delete. */
  readonly #leaveGone = (): void => {
    const { kind, id, object, problem } = this;
    if (object) this.#bases.set(keyOf(object.kind, object.id), object.baseId);
    // The core can refuse for another reason too, but not give the list then.
    if (id === null || !problem || !this.lists.of(kind) || this.lists.find(kind, id)) return;
    const baseId = this.#bases.get(keyOf(kind, id));
    if (baseId !== undefined) untrack(() => this.#showBase(kind, baseId));
  };

  /** Shows the base of an object that is gone, or nothing when the game does not have that. */
  #showBase(kind: Kind, baseId: string | null): void {
    if (baseId !== null && this.lists.find(kind, baseId)) this.#show(kind, baseId);
    else this.#showKind(kind);
  }

  /** Shows an object, to which back goes from the next one. */
  readonly open = (kind: Kind, id: string): void => {
    this.#shell.visit(this.#placeOf(kind, id));
    this.#show(kind, id);
  };

  /**
   * Shows another kind's tree, and the object last picked in it. With none picked the tree is a place of its own, so that back
   * goes to the object the user left.
   */
  readonly openKind = (kind: Kind): void => {
    if (kind === this.kind) return;
    const id = this.#ids[kind];
    if (id) this.open(kind, id);
    else {
      this.#shell.visit(this.#placeOfKind(kind));
      this.#showKind(kind);
    }
  };

  /** What shows now, as a place to go back to. */
  readonly placeNow = (): Place =>
    this.id === null ? this.#placeOfKind(this.kind) : this.#placeOf(this.kind, this.id);

  /** A kind's tree with nothing picked in it, as a place to go back to. */
  #placeOfKind(kind: Kind): Place {
    const show = () => this.#showKind(kind);
    return { key: kind, name: () => kindLooks[kind].name, note: "", show };
  }

  /** Shows a kind's tree with nothing picked in it. */
  #showKind(kind: Kind): void {
    sendTyped();
    this.kind = kind;
    const { [kind]: _, ...ids } = this.#ids;
    this.#picked = { map: this.#shell.map?.id ?? 0, ids };
  }

  #show(kind: Kind, id: string): void {
    // What is typed is for the object that shows still.
    sendTyped();
    // Why there was none by this id can be from before one was made with it.
    if (this.#objects.problem({ kind, id })) this.#objects.forget({ kind, id });
    this.kind = kind;
    this.#picked = { map: this.#shell.map?.id ?? 0, ids: { ...this.#ids, [kind]: id } };
  }

  /** An object as a place to go back to, where its fields are scrolled as they were. */
  #placeOf(kind: Kind, id: string): Place {
    let scrolled = 0;
    return {
      key: keyOf(kind, id),
      name: () => this.lists.find(kind, id)?.name ?? id,
      note: id,
      leave: () => {
        // Another page may show by now, and the list be gone.
        scrolled = this.panel.list?.scrollTop ?? this.panel.scrolledOf({ kind, id }) ?? scrolled;
      },
      there: () => !this.lists.of(kind) || this.lists.find(kind, id) !== undefined,
      show: async () => {
        this.#show(kind, id);
        await this.#objects.caughtUp({ kind, id });
        await tick();
        // The user may have gone on already.
        const { list } = this.panel;
        if (this.kind === kind && this.id === id && list) list.scrollTop = scrolled;
      },
    };
  }

  /** An object for what shows something of it beside the one picked; null until it is there. */
  seen(kind: Kind, id: string): ObjectView | null {
    const object = this.#objects.get({ kind, id });
    return object && inMode(object);
  }

  /** An object as the map has it now, when the page has it so; null when it has to be read. */
  now(kind: Kind, id: string): ObjectView | null {
    return this.#objects.now({ kind, id });
  }

  /** An object as the map has it now, whether it shows or not. */
  async read(kind: Kind, id: string): Promise<ObjectView> {
    await this.#objects.caughtUp({ kind, id });
    return this.#objects.get({ kind, id }) ?? messages.object({ kind, id });
  }

  /** The objects whose fields name an object: null until they are found, or with why they were not. */
  usersOf({ kind, id }: Asked): { found: ObjectUser[] | null; problem: string } {
    return {
      found: this.#users.get({ kind, id }),
      problem: this.#users.problem({ kind, id }),
    };
  }

  readonly set = async (values: NewValue[]): Promise<string | null> => {
    const { object } = this;
    return object && this.setOf(object, values);
  };

  /** Sets fields of an object as one edit. Gives why it was refused, or null once the page has the new values. */
  async setOf({ kind, id }: Asked, values: NewValue[]): Promise<string | null> {
    try {
      await messages.set({ kind, id, values });
      await this.#objects.caughtUp({ kind, id });
      return null;
    } catch (error) {
      return errorText(error);
    }
  }

  /** Puts the cursor in the field with the name of the object picked, once that shows. */
  readonly rename = async (): Promise<void> => {
    const { panel, picked } = this;
    if (!picked) return;
    if (this.object?.kind !== picked.kind || this.object.id !== picked.id) {
      await this.#objects.caughtUp(picked);
      await tick();
      // The user may have gone on already.
      if (this.kind !== picked.kind || this.id !== picked.id) return;
    }
    const { object } = this;
    if (!object) return;
    if (object.readOnly !== null) {
      this.#shell.say(t("details.readOnly", { reason: object.readOnly }), { warn: true });
      return;
    }
    const field = nameField(object);
    if (field) await panel.focus(field);
  };

  /** Copies the field selected when the user is among the fields, and else the object. */
  readonly copy = (): void => {
    const { selected } = this.panel;
    if (this.zone === "fields" && selected) this.panel.copy(selected);
    else if (this.picked) this.actions.copy(this.picked.kind, this.picked.id);
  };

  /** Pastes into the field selected when the user is among the fields, and else as a new object. */
  readonly paste = (): void => {
    const { selected } = this.panel;
    if (this.zone === "fields" && selected) void this.panel.paste(selected);
    else void this.actions.paste();
  };
}

const keyOf = (kind: Kind, id: string): string => `${kind}:${id}`;
