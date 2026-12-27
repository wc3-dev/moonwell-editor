/** For the tests of the pages that show a map's triggers: a core with a few of them, and a shell with that map open. */
import { SvelteMap } from "svelte/reactivity";
import {
  connect,
  type TreeItem,
  type TriggerItemKind,
  type TriggerTree,
  type TriggerView,
} from "../bridge/index.ts";
import { answered, FakeCore, idOf, mapAt, refused } from "../bridge/testing.ts";
import type { MapBeside, OpenMap, Place, Shell, View } from "../controls/index.ts";

type Answer = ReturnType<typeof answered>;
export type Answers = Record<string, (args: never) => Answer>;

export function itemOf(
  id: number,
  parent: number | null,
  kind: TriggerItemKind,
  name: string,
  more: Partial<TreeItem> = {},
): TreeItem {
  return { id, parent, kind, name, enabled: true, expanded: true, ...more };
}

export function triggerOf(id: number, more: Partial<TriggerView> = {}): TriggerView {
  return {
    id,
    kind: "trigger",
    name: `Trigger ${id}`,
    description: "",
    enabled: true,
    initiallyOn: true,
    runOnInit: false,
    events: [],
    conditions: [],
    actions: [],
    code: null,
    ...more,
  };
}

// After any other message that works, the triggers are another version.
const reading = [
  ...["catalog", "tree", "cards", "trigger", "variable", "choices", "copyFunction"],
  ...["emptiedByDelete", "emptiedBySetVariable", "meanings"],
  "objects.tree",
];

/** A map's triggers at the other end of the bridge. The page is connected, and the shell has the map open. */
export class FakeTriggers {
  tree: TriggerTree;
  /** What the test answers in place of this, by the message. */
  readonly answers: Answers;
  /** What the pages showed in the status bar. */
  readonly said: { text: string; warn: boolean }[] = [];
  /** The pages that were asked for. */
  readonly shown: string[] = [];
  /** What the map beside the page's work is told; null until the page asks for that map, which shows nothing here. */
  beside: MapBeside | null = null;
  readonly core: FakeCore;
  readonly shell: Shell;
  readonly #map = new SvelteMap<"open", OpenMap>();
  #version = 1;

  constructor(items: TreeItem[], answers: Answers = {}) {
    this.tree = { items, problem: null, headerComment: "", headerCode: "", language: "jass" };
    this.answers = answers;
    this.core = new FakeCore(({ command, args }) => this.#answer(command, args));
    connect(this.core);
    const map = this.#map;
    this.shell = {
      get map() {
        return map.get("open") ?? null;
      },
      opening: false,
      problems: [],
      warnings: [],
      facts: [],
      beforeSave: async () => {},
      say: (text, { warn = false } = {}) => void this.said.push({ text, warn }),
      keyOf: (command) => ({ rename: "F2", deleteObject: "Delete" })[command] ?? "",
      hasKey: ({ key, shiftKey }) => shiftKey && key === "A",
      visit: (_place: Place) => {},
      show: (page) => void this.shown.push(page),
      shows: () => true,
      unfold: () => {},
      showObject: null,
      showSound: null,
      usedBy: null,
      mapBeside: (beside) => {
        this.beside = beside;
        return { component: () => ({}), props: {} } as unknown as View;
      },
      importer: null,
    };
    this.open("A");
  }

  /** Opens a map at a path: the same one once more reads it again. */
  open(path: string): void {
    this.#version++;
    this.#map.set("open", { id: idOf(path), info: mapAt(path), state: this.#state });
  }

  /** The triggers are others now, as after an edit or an undo. */
  change(tree: Partial<TriggerTree> = {}): void {
    this.#version++;
    this.tree = { ...this.tree, ...tree };
    const open = this.#map.get("open") as OpenMap;
    this.#map.set("open", { ...open, state: this.#state });
  }

  /** What the core was asked by a message, in order. */
  asked(message: string): unknown[] {
    const command = `triggers.${message}`;
    return this.core.asked.filter((each) => each.command === command).map(({ args }) => args);
  }

  get #state() {
    const part = { version: this.#version, changes: 0 };
    const parts = { triggers: part, objects: part, terrain: part, sounds: part, imports: part };
    return { dirty: false, canUndo: false, canRedo: false, parts };
  }

  #answer(command: string, args: unknown): Answer {
    const message = command.replace("triggers.", "");
    const own = this.answers[message]?.(args as never);
    const answer = own ?? this.#usual(message, args as { id?: number });
    if (answer.ok && !reading.includes(message)) this.change();
    return answer;
  }

  #usual(message: string, { id = -1 }: { id?: number }): Answer {
    if (message === "tree") return answered(this.tree);
    if (message.startsWith("emptiedBy")) return answered([]);
    if (message !== "trigger") return answered();
    const item = this.tree.items.find((each) => each.id === id);
    if (!item) return refused("notThere", `No ${id}.`);
    const { kind, name } = item;
    return answered(triggerOf(id, { kind, name, code: `// ${name}` }));
  }
}
