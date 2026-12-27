import { untrack } from "svelte";
import { SvelteMap } from "svelte/reactivity";
import {
  FromMap,
  part,
  type TreeItem,
  type TriggerTree,
  type TriggerView,
} from "../bridge/index.ts";
import { type Shell, sayWhy, t } from "../controls/index.ts";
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
  // What the user opened, and the path of the map it is in: another map starts with none.
  #opened = $state.raw<Opened & { map: string }>({ ...none, map: "" });
  // What was typed in a script, by its id, from when it is sent until the page has it back: the map's text is an older one until
  // then. What the core refused stays, as in any box.
  readonly #sent = new SvelteMap<number, { code: string }>();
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
    if (this.#opened.map !== this.#shell.map?.info.path || this.#opened.ids.length === 0)
      return none;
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

  /** Its text as the map has it, or will have it; null until it is there. */
  readonly text: string | null = $derived.by(() => {
    const { shown } = this;
    if (!shown) return null;
    const sent = this.#sent.get(shown.id);
    if (sent) return sent.code;
    if (shown.kind === "root") return this.tree?.headerCode ?? null;
    const trigger = this.#triggers.get({ id: shown.id });
    return trigger && (trigger.code ?? "");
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
   * Lets go of what is kept of the scripts opened that the map has no more: a new one gets the id of one that was deleted. One that
   * an undo brings back is open again, as the map has it.
   */
  readonly #dropGone = (): void => {
    const { ids, map } = this.#opened;
    if (ids.length === 0 || map !== this.#shell.map?.info.path || !this.tree) return;
    const gone = ids.filter((id) => !this.items.has(id));
    untrack(() => {
      for (const id of gone) this.#drop(id);
    });
  };

  #drop(id: number): void {
    this.#sent.delete(id);
    this.#withCode((code) => code.close(id));
  }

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
    const map = this.#shell.map?.info.path ?? "";
    const { map: before } = this.#opened;
    // Another map has other scripts by the same ids.
    if (before !== "" && before !== map) {
      this.#withCode((code) => code.closeAll());
      this.#sent.clear();
    }
    this.#opened = { ...withOpened(before === map ? this.#open : none, id), map };
    this.#shell.show(pageId);
  };

  /** Shows a script that is open. */
  readonly show = (id: number): void => {
    this.#opened = { ...this.#opened, shown: id };
  };

  readonly close = (id: number): void => {
    this.#withCode((code) => code.close(id));
    this.#opened = { ...this.#opened, ...withClosed(this.#open, id) };
  };

  /** Monaco, which this editor has one of as long as the page is open. */
  code(): Promise<CodeEditor> {
    this.#code ??= this.#start();
    return this.#code;
  }

  async #start(): Promise<CodeEditor> {
    try {
      const { CodeEditor } = await import("./monaco/codeEditor.ts");
      return await CodeEditor.start((id, text) => void this.#send(id, text));
    } catch (error) {
      this.#code = null;
      throw error;
    }
  }

  async #send(id: number, code: string): Promise<void> {
    const isRoot = this.items.get(id)?.kind === "root";
    const sending = isRoot ? messages.setHeader({ code }) : messages.setCode({ id, code });
    const sent = { code };
    // It is sent also while Svelte takes the page away, where a plain write would throw.
    untrack(() => this.#sent.set(id, sent));
    try {
      await sending;
      await (isRoot ? this.caughtUp() : this.#triggers.caughtUp({ id }));
      // More may have been typed and sent meanwhile.
      if (this.#sent.get(id) === sent) this.#sent.delete(id);
    } catch (error) {
      sayWhy(this.#shell, error);
    }
  }
}

/** What an item of the tree is called: the map's own script has no name in the map. */
export const nameOf = ({ kind, name }: Pick<TreeItem, "kind" | "name">) =>
  kind === "root" ? t("triggers.mapScript") : name;
