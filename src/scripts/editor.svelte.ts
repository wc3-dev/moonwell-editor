import { untrack } from "svelte";
import { SvelteMap } from "svelte/reactivity";
import {
  FromMap,
  lastSent,
  part,
  type TreeItem,
  type TriggerTree,
  type TriggerView,
} from "../bridge/index.ts";
import { type Place, type Shell, sayWhy, t } from "../controls/index.ts";
import type { CodeEditor } from "./monaco/codeEditor.ts";
import { type Opened, stillThere, withClosed, withOpened } from "./opened.ts";

const messages = part("triggers");

const none: Opened = { ids: [], shown: null };

/** The id of the page, by which the shell shows it. */
export const pageId = "showScripts";

/**
 * The script editor (mdlsvensson, 2026-10-31): a script at full size in Monaco, and those opened beside it. They stay open
 * while the map does, each as the user left it.
 */
export class ScriptEditor {
  readonly #shell: Shell;
  readonly #trees: FromMap<object, TriggerTree>;
  readonly #triggers: FromMap<{ id: number }, TriggerView>;
  // What the user opened, and the number of the map it is in: another map starts with none.
  #opened = $state.raw<Opened & { map: number }>({ ...none, map: 0 });
  // What was typed last in each script, here or on its card, by its id: an answer of the core's that was asked for before it was sent
  // has an older text. `map` is the number of the map it is in, and `message` that which it was sent by.
  readonly #sent = new SvelteMap<
    number,
    { code: string; map: number | undefined; message: number }
  >();
  // Monaco, started by the first script that shows: it is large, and most maps never ask for it. One that did not start is null
  // again, for the next script to try.
  #code: Promise<CodeEditor> | null = null;

  /** The map's trigger tree, which the trigger page shows too; null until it is there. */
  readonly tree: TriggerTree | null = $derived.by(() => this.#trees.get({}));

  /** Its items, by their ids. */
  readonly items: ReadonlyMap<number, TreeItem> = $derived.by(
    () => new Map(this.tree?.items.map((item) => [item.id, item])),
  );

  readonly #open: Opened = $derived.by(() => {
    if (this.#opened.map !== this.#shell.map?.id || this.#opened.ids.length === 0) return none;
    return this.tree ? stillThere(this.#opened, this.items) : this.#opened;
  });

  /** Whether no script is open. */
  readonly empty: boolean = $derived.by(() => this.#open.ids.length === 0);

  /** The scripts opened, in the order they were. One that is renamed or deleted elsewhere is so here too. */
  readonly scripts: TreeItem[] = $derived.by(() =>
    this.#open.ids.flatMap((id) => this.items.get(id) ?? []),
  );

  /** The one that shows; null for none. */
  readonly shown: TreeItem | null = $derived.by(() => {
    const { shown } = this.#open;
    return shown === null ? null : (this.items.get(shown) ?? null);
  });

  /** The text of the map's own script; null until it is there. */
  readonly mapScript: string | null = $derived.by(() => {
    const { tree } = this;
    const root = tree?.items.find(({ kind }) => kind === "root");
    if (!tree || !root) return null;
    return this.newest(root.id, tree.headerCode, (message) => this.#trees.isAfter({}, message));
  });

  /** Its text as the map has it, or will have it; null until it is there. */
  readonly text: string | null = $derived.by(() => {
    const { shown } = this;
    if (!shown) return null;
    if (shown.kind === "root") return this.mapScript;
    const args = { id: shown.id };
    const trigger = this.#triggers.get(args);
    const code = trigger && (trigger.code ?? "");
    return this.newest(shown.id, code, (message) => this.#triggers.isAfter(args, message));
  });

  constructor(shell: Shell) {
    this.#shell = shell;
    this.#trees = new FromMap(shell, ["triggers"], () => messages.tree());
    this.#triggers = new FromMap(shell, ["triggers"], messages.trigger);
    // A script is deleted while another page shows, so it goes on as long as this editor does.
    $effect.root(() => {
      $effect(this.#dropGone);
    });
  }

  /**
   * Lets go of what is kept of the scripts opened that the map has no more: a new one gets the id of one whose making was undone. One
   * that comes back is open again, as the map has it.
   */
  readonly #dropGone = (): void => {
    const { ids, map } = this.#opened;
    if (ids.length === 0 || map !== this.#shell.map?.id || !this.tree) return;
    const there = stillThere(this.#opened, this.items).ids;
    const gone = ids.filter((id) => !there.includes(id));
    untrack(() => {
      for (const id of gone) this.#drop(id);
    });
  };

  #drop(id: number): void {
    this.#sent.delete(id);
    this.#triggers.forget({ id });
    this.#withCode((code) => code.close(id, true));
  }

  /** Lets go of all that is kept by an id that the core has just given to a new item. */
  readonly forget = (id: number): void => {
    this.#drop(id);
    this.#opened = { ...this.#opened, ...withClosed(this.#opened, id) };
  };

  /** Has Monaco do something, if it was started. Why it did not start is said where it is to show. */
  #withCode(act: (code: CodeEditor) => unknown): void {
    this.#code?.then(act).catch(() => {});
  }

  /** Why the tree cannot be shown; "" when it can. */
  get problem(): string {
    return this.#trees.problem({});
  }

  /** Ends once the tree is as the map is now. */
  caughtUp(): Promise<void> {
    return this.#trees.caughtUp({});
  }

  /** Opens a script, or goes to it when it is open, on this editor's page. */
  readonly open = (id: number): void => {
    const map = this.#shell.map?.id ?? 0;
    const { map: before } = this.#opened;
    // Another map has other scripts by the same ids.
    if (before !== 0 && before !== map) {
      this.#withCode((code) => code.closeAll());
      this.#sent.clear();
    }
    this.#opened = { ...withOpened(before === map ? this.#open : none, id), map };
    this.#shell.show(pageId);
    this.#visit();
  };

  /** Shows a script that is open. */
  readonly show = (id: number): void => {
    this.#opened = { ...this.#opened, shown: id };
    this.#visit();
  };

  readonly close = (id: number): void => {
    const { shown } = this.#open;
    this.#withCode((code) => code.close(id));
    this.#opened = { ...this.#opened, ...withClosed(this.#open, id) };
    // The one beside it shows then.
    if (shown === id) this.#visit();
  };

  #visit(): void {
    const place = this.placeNow();
    if (place) this.#shell.visit(place);
  }

  /** The script that shows, as a place to go back to for as long as it is open; null for none. */
  readonly placeNow = (): Place | null => {
    const { shown } = this;
    if (!shown) return null;
    const { id } = shown;
    return {
      key: `scripts:${id}`,
      name: () => nameOf(this.items.get(id) ?? shown),
      note: "",
      there: () => this.#open.ids.includes(id),
      show: () => this.show(id),
    };
  };

  /** Monaco, which this editor has one of as long as the page is open. */
  code(): Promise<CodeEditor> {
    this.#code ??= this.#start();
    return this.#code;
  }

  async #start(): Promise<CodeEditor> {
    try {
      const { CodeEditor } = await import("./monaco/codeEditor.ts");
      return await CodeEditor.start((id, text) => {
        // The scripts in Monaco are those of the map that they were opened in.
        if (this.#opened.map === this.#shell.map?.id) void this.send(id, text);
      });
    } catch (error) {
      this.#code = null;
      throw error;
    }
  }

  /**
   * The text of a script as the user left it, wherever it was typed: this editor and the script's card show the same.
   * @param text What the map had when the core was last asked.
   * @param isAfter Whether that was after a message of the page's (`FromMap.isAfter`).
   */
  newest(id: number, text: string, isAfter: (message: number) => boolean): string;
  newest(id: number, text: string | null, isAfter: (message: number) => boolean): string | null;
  newest(id: number, text: string | null, isAfter: (message: number) => boolean): string | null {
    const sent = this.#sent.get(id);
    const isNewer = sent && sent.map === this.#shell.map?.id && !isAfter(sent.message);
    return isNewer ? sent.code : text;
  }

  /** Sends the text of a script that the user typed. What the core refuses shows until the triggers are others, and why is said. */
  async send(id: number, code: string): Promise<void> {
    const isRoot = this.items.get(id)?.kind === "root";
    const sending = isRoot ? messages.setHeader({ code }) : messages.setCode({ id, code });
    // It is sent also while Svelte takes the page away, where a plain write would throw.
    untrack(() => this.#sent.set(id, { code, map: this.#shell.map?.id, message: lastSent() }));
    try {
      await sending;
    } catch (error) {
      sayWhy(this.#shell, error);
    }
  }
}

/** What an item of the tree is called: the map's own script has no name in the map. */
export const nameOf = ({ kind, name }: Pick<TreeItem, "kind" | "name">) =>
  kind === "root" ? t("triggers.mapScript") : name;
