/** For the tests of the AI editor: a core with an AI in a file and one in the map, and a shell with that map open. */
import { render } from "@testing-library/svelte";
import { SvelteMap } from "svelte/reactivity";
import {
  type AiEntryView,
  type AiView,
  aiRules,
  connect,
  type FunctionView,
  type ImportUses,
  type Kind,
  type ParameterChoices,
} from "../bridge/index.ts";
import { answered, FakeCore, idOf, mapAt, refused } from "../bridge/testing.ts";
import type { OpenMap, Shell } from "../controls/index.ts";
import { showPage } from "../controls/testing.ts";
import { functionOf, parameterOf } from "../functions/testing.ts";
import { ObjectLists } from "../lists/index.ts";
import { entryOf } from "../lists/testing.ts";
import { SharedCode } from "../scripts/index.ts";
import AiShelf from "./AiShelf.svelte";
import type { AiEditor } from "./editor.svelte.ts";
import { ai } from "./index.ts";

type Answer = ReturnType<typeof answered>;

/** A condition that asks whether there is that much gold, and its parameters. */
export function goldOf(gold: string): FunctionView {
  const amount = functionOf("0/p0", "Current gold amount", { name: "GetGold", kind: "call" });
  return functionOf("0", "Integer Comparison", {
    name: "OperatorCompareInteger",
    kind: "condition",
    parameters: [
      parameterOf("0/p0", {
        name: "Value",
        kind: "function",
        value: "GetGold",
        text: "(Gold)",
        function: amount,
      }),
      parameterOf("0/p1", {
        name: "Operator",
        kind: "preset",
        value: "OperatorEqual",
        text: " is ",
      }),
      parameterOf("0/p2", { name: "Value", kind: "value", value: gold, text: gold, typed: gold }),
    ],
  });
}

const always = { condition: aiRules.always, asks: null };
const own = { condition: aiRules.ownCondition, asks: goldOf("5") };

export const file: AiEntryView = {
  id: "C:\\Maps\\rush.wai",
  name: "Rush",
  race: "human",
  inMap: false,
  changed: false,
  problem: null,
};
export const inMap: AiEntryView = {
  id: "war3mapImported\\old.wai",
  name: "Old",
  race: "orc",
  inMap: true,
  changed: false,
  problem: "It can only be looked at.",
};

const skills = (code: string) => Array.from({ length: aiRules.heroLevels }, () => code);

/** An AI with a few lines in every list. */
export function viewOf(entry: AiEntryView): AiView {
  const peasant = { kind: "unit", code: "hpea", town: aiRules.anyTown } as const;
  const path = entry.id.replace(/wai$/, "ai");
  return {
    entry,
    script: entry.inMap ? { path, state: "made", problem: null } : null,
    options: ["melee"],
    goldWorker: "hpea",
    lumberWorker: "hpea",
    hall: "htow",
    mine: "htow",
    conditions: [
      { id: 4, name: "Rich", asks: goldOf("500"), uses: 1 },
      { id: 2, name: "Later", asks: null, uses: 0 },
    ],
    heroes: [
      {
        code: "Hpal",
        abilities: ["AHhb", "AHds"],
        skills: [skills("AHhb"), skills("AHhb"), skills("AHhb")],
      },
      { code: "", abilities: [], skills: [[], [], []] },
      { code: "", abilities: [], skills: [[], [], []] },
    ],
    orders: [
      { heroes: [0, 1, 2], chance: 100 },
      { heroes: [1, 0, 2], chance: 0 },
    ],
    builds: [
      { line: { ...peasant, code: "htow" }, count: 1, when: always },
      { line: peasant, count: 1, when: always },
      { line: peasant, count: 2, when: { condition: 4, asks: null } },
      { line: { kind: "expansion", code: "", town: 2 }, count: 1, when: own },
    ],
    harvests: [{ line: { resource: "gold", town: 0, workers: 5 }, when: always }],
    targets: [{ line: { kind: "creepCamp", from: 0, to: 9, flyers: true }, when: always }],
    groups: [
      {
        id: 7,
        name: "All Units",
        units: [
          { line: { code: "hfoo", min: 2, max: 4 }, when: always },
          { line: { code: "1HIA", min: -1, max: -1 }, when: always },
        ],
        waves: 1,
      },
      { id: 3, name: "Few", units: [], waves: 0 },
    ],
    waves: [{ line: { group: 7, delay: 90 }, repeated: true }],
    repeatedWaves: 1,
    minimumForces: aiRules.firstHeroOnly,
    initialDelay: 60,
    names: { h000: "Only Here" },
  };
}

const objects: Partial<Record<Kind, ReturnType<typeof entryOf>[]>> = {
  unit: [
    entryOf("htow", "Town Hall"),
    entryOf("hpea", "Peasant"),
    entryOf("hfoo", "Footman"),
    entryOf("Hpal", "Paladin"),
    entryOf("ogru", "Grunt"),
  ],
  ability: [entryOf("AHhb", "Holy Light"), entryOf("AHds", "Divine Shield")],
  upgrade: [entryOf("Rhme", "Iron Forged Swords")],
};

const reading = [
  "list",
  "scripts",
  "script",
  "view",
  "types",
  "functions",
  "choices",
  "exportScript",
];

const choices: ParameterChoices = {
  type: "Integer",
  presets: [],
  variables: [],
  functions: [
    {
      value: "GetGold",
      text: "Resources - Current Gold Amount",
      reads: "Resources - Current Gold Amount",
      empty: false,
    },
    {
      value: "GetWood",
      text: "Resources - Current Lumber Amount",
      reads: "Resources - Current Lumber Amount",
      empty: false,
    },
  ],
  value: true,
  lines: false,
  object: null,
  files: [],
  ready: [],
  clicks: [],
  number: null,
};

/** The AIs at the other end of the bridge. The page is connected, and the shell has the map open. */
export class FakeAis {
  views: AiView[] = [viewOf(file), viewOf(inMap)];
  /** The scripts that are beside no AI, by their paths. */
  scripts: Record<string, string> = {};
  /** The triggers that start the script of an AI in the map. */
  starters: string[] = [];
  /** What the test answers in place of this, by the message. */
  readonly answers: Record<string, (args: never) => Answer> = {};
  readonly said: { text: string; warn: boolean }[] = [];
  /** The areas that the page unfolded. */
  readonly unfolded: string[] = [];
  readonly core: FakeCore;
  readonly shell: Shell;
  readonly #map = new SvelteMap<"open", OpenMap>();
  #version = 1;

  constructor() {
    this.core = new FakeCore(({ command, args }) => this.#answer(command, args as never));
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
      openMap: async () => {},
      say: (text, { warn = false } = {}) => void this.said.push({ text, warn }),
      keyOf: () => "",
      hasKey: () => false,
      visit: () => {},
      show: () => {},
      showSettings: () => {},
      shows: () => true,
      unfold: (area) => void this.unfolded.push(area),
      showObject: null,
      showSound: null,
      mapBeside: null,
      importer: null,
      usedBy: null,
    };
    this.change();
  }

  /** The AIs are others now, as after an edit or an undo. */
  change(
    change: Partial<AiView> = {},
    of = 0,
    info = this.#map.get("open")?.info ?? mapAt("A"),
  ): void {
    this.#version++;
    this.views = this.views.map((view, at) => (at === of ? { ...view, ...change } : view));
    const part = { version: this.#version, changes: 0 };
    const parts = { ai: part, imports: part, triggers: part, objects: { version: 1, changes: 0 } };
    const state = {
      dirty: false,
      canUndo: false,
      canRedo: false,
      title: null,
      options: null,
      parts,
    };
    this.#map.set("open", { id: idOf(info.path), info, state });
  }

  /** Another map is open now, with the same AIs. */
  open(path: string): void {
    this.change({}, 0, mapAt(path));
  }

  /** What the core was asked by a message, in order, without the AI's id. */
  asked(message: string): unknown[] {
    return this.core.asked
      .filter(({ command }) => command === `ai.${message}`)
      .map(({ args }) => {
        const { id: _, ...rest } = args as { id?: string };
        return rest;
      });
  }

  #answer(command: string, args: { id: string; kind: Kind }): Answer {
    if (command === "objects.tree") return answered(objects[args.kind] ?? []);
    if (command === "imports.uses") return answered([this.#usesOf(args as never)]);
    const message = command.replace("ai.", "");
    const answer = this.answers[message]?.(args as never) ?? this.#usual(message, args);
    if (answer.ok && !reading.includes(message)) this.change();
    return answer;
  }

  #usesOf({ paths: [path = ""] }: { paths: string[] }): ImportUses {
    const uses = this.starters.map((name) => ({
      user: "trigger" as const,
      file: path,
      name,
      field: "",
      kind: null,
      id: null,
      follows: true,
    }));
    return { path, uses, ofGame: false };
  }

  #usual(message: string, args: { id: string; path?: string; text?: string }): Answer {
    const { id, path = "", text = "" } = args;
    if (message === "list") return answered(this.views.map(({ entry }) => entry));
    if (message === "scripts") return answered(Object.keys(this.scripts));
    if (message === "script") {
      const there = this.scripts[path];
      return there === undefined
        ? refused("noAi", `No ${path}.`)
        : answered({ path, text: there, problem: null });
    }
    if (message === "setScript") this.scripts = { ...this.scripts, [path]: text };
    if (message === "types") {
      return answered({
        heroes: ["Hpal"],
        units: ["hpea", "hfoo"],
        buildings: ["htow"],
        upgrades: ["Rhme"],
      });
    }
    if (message === "functions") {
      return answered(
        ["Integer Comparison", "And"].map((title) => ({
          name: title === "And" ? "GetBooleanAnd" : "OperatorCompareInteger",
          kind: "condition",
          category: "",
          title,
          sentence: [],
          hint: "",
        })),
      );
    }
    if (message === "choices") return answered(choices);
    if (message !== "view") return answered();
    const view = this.views.find(({ entry }) => entry.id === id);
    return view ? answered(view) : refused("noAi");
  }
}

/** Shows the AI editor, every area of it. */
export function showAi() {
  const ais = new FakeAis();
  const subject = ai(ais.shell, new ObjectLists(ais.shell), new SharedCode());
  const { page } = subject;
  const { editor } = page.stage.props as { editor: AiEditor };
  showPage(page);
  // The page has its shelf at times only. Here it is there from the start.
  render(AiShelf, { editor });
  const run = (id: string) => subject.commands.find((command) => command.id === id)?.run();
  const ready = (id: string) =>
    subject.commands.find((command) => command.id === id)?.ready?.() ?? false;
  return { ais, editor, subject, run, ready };
}
