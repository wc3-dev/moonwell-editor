import {
  type AiEntryView,
  type AiList,
  type AiPlace,
  type AiRace,
  type AiTypes,
  type AiView,
  type AiWhenView,
  aiRules,
  errorText,
  FromMap,
  type FunctionEntry,
  type FunctionView,
  type ImportUses,
  isRefusal,
  type ParameterChoices,
  type ParameterKind,
  part,
} from "../bridge/index.ts";
import { type MenuItem, type MenuPlace, type Shell, sendTyped, t } from "../controls/index.ts";
import { type OpenParameter, openIn, parametersOf } from "../functions/index.ts";
import type { ObjectLists } from "../lists/index.ts";
import { type LineRow, Names, rowsOf } from "./rows.ts";
import { type Section, sectionNames } from "./texts.ts";

const messages = part("ai");
const files = part("imports");

/** A parameter of a condition, as the core is asked about it. */
type InCondition = { id: string; place: AiPlace; index: number; path: string };

/** What the page keeps of one map while it is open. It has no `$derived`, which would end with the page that read it first. */
class Here {
  /** The AI that is picked, by its id; null until one is. */
  ai = $state.raw<string | null>(null);
  section = $state.raw<Section>("general");
  /** The group that is opened, by its number; null for the list of them. */
  group = $state.raw<number | null>(null);
  /** The places of the lines selected, in order. */
  lines = $state.raw<readonly number[]>([]);
  /** The line that Shift selects from, and the arrows go from. */
  at = $state(0);
  /** The parameter that is open of the condition of the line selected, by its path from the condition's own; null for none. */
  parameter = $state.raw<string | null>(null);
  /** Whether it asks before it deletes the conditions selected, which lines have. */
  deleting = $state(false);
  /** What was typed to find something to add. */
  finds = $state("");
  /** The race it asks whether to change to. */
  race = $state.raw<AiRace | null>(null);
  /** The AI it asks whether to close without its changes. */
  closing = $state.raw<AiEntryView | null>(null);
  /** The AI that goes into the map, where another file has its path: it asks whether to replace that. */
  adding = $state.raw<AiEntryView | null>(null);
  /** The AI it asks whether to take from the map, as something starts its script; and what does. */
  removing = $state.raw<{ entry: AiEntryView; starters: string[] } | null>(null);
  /** The group whose name is typed in the contents, by its number. */
  renaming = $state.raw<number | null>(null);
  menu = $state.raw<{ items: MenuItem[]; at: MenuPlace } | null>(null);
}

/** The AI editor: the AIs of the open map and of files beside it, and the parts of the one that is picked. */
export class AiEditor {
  readonly lists: ObjectLists;
  readonly #shell: Shell;
  readonly #entries: FromMap<object, AiEntryView[]>;
  readonly #views: FromMap<{ id: string }, AiView>;
  readonly #types: FromMap<{ race: AiRace }, AiTypes>;
  readonly #functions: FromMap<object, FunctionEntry[]>;
  readonly #choices: FromMap<InCondition, ParameterChoices>;
  readonly #uses: FromMap<{ paths: string[] }, ImportUses[]>;
  /** The box of a condition that the user asked for, until the inspector has the cursor in it: its name, or the open value. */
  #asksFor = $state<"name" | "value" | null>(null);
  /** Goes up as a file is opened or closed, which is no change of the map. */
  #opened = $state(0);
  #last: AiView | null = null;

  readonly #path = $derived.by(() => this.#shell.map?.info.path);

  /** What the user has picked here. Another map starts anew. */
  readonly here: Here = $derived.by(() => {
    void this.#path;
    return new Here();
  });

  /** Every AI there is; null until they are there. */
  readonly entries: AiEntryView[] | null = $derived.by(() => this.#entries.get({}));

  /** The one that is picked, or the first; null for none. */
  readonly entry: AiEntryView | null = $derived.by(() => {
    const { entries } = this;
    return entries?.find(({ id }) => id === this.here.ai) ?? entries?.[0] ?? null;
  });

  /** All that it has. Until that is there it is the one before, so the page does not blink. */
  readonly ai: AiView | null = $derived.by(() => {
    const id = this.entry?.id;
    const view = id === undefined ? null : this.#views.get({ id });
    if (id === undefined || view || this.#views.problem({ id })) this.#last = view;
    return this.#last;
  });

  /** What the types and conditions of the AI are called. */
  readonly names: Names | null = $derived.by(() => this.ai && new Names(this.ai, this.lists));

  /** What the AI's race has; null until it is there. */
  readonly types: AiTypes | null = $derived.by(
    () => this.ai && this.#types.get({ race: this.ai.entry.race }),
  );

  /** The group that is opened; null while the list of them shows. */
  readonly group = $derived.by(() => {
    const { section, group } = this.here;
    return (section === "groups" && this.ai?.groups.find(({ id }) => id === group)) || null;
  });

  /** The list on the stage; null for a part that is none. */
  readonly list: AiList | null = $derived.by(() => {
    const { section } = this.here;
    if (section === "general" || section === "heroes") return null;
    return this.group ? "units" : section;
  });

  readonly rows: LineRow[] = $derived.by(() =>
    this.ai && this.names && this.list
      ? rowsOf(this.ai, this.names, this.list, this.group?.id ?? null)
      : [],
  );

  /** The lines selected that are there still. */
  readonly lines: readonly number[] = $derived.by(() =>
    this.here.lines.filter((line) => line < this.rows.length),
  );

  /** When the line selected counts; null for none, and for a line that counts always by its kind. */
  readonly when: AiWhenView | null = $derived.by(() => {
    const { ai, line } = this;
    if (!ai || line === null) return null;
    const lines = { ...ai, units: ai.groups[this.groupIndex]?.units ?? [] };
    switch (this.list) {
      case "builds":
      case "harvests":
      case "targets":
      case "units":
        return lines[this.list][line]?.when ?? null;
      default:
        return null;
    }
  });

  /** Whether the line selected is a condition, or has one of its own, and what that asks. */
  readonly asked: { asks: FunctionView | null } | null = $derived.by(() => {
    if (this.when?.condition === aiRules.ownCondition) return this.when;
    const line = this.list === "conditions" ? this.line : null;
    return (line !== null && this.ai?.conditions[line]) || null;
  });

  /** The parameter of it that is open, or the one around it when an undo took it away; null for none. */
  readonly parameter: OpenParameter | null = $derived.by(() => {
    const { parameter } = this.here;
    const asks = this.asked?.asks;
    return asks && parameter !== null && !this.readOnly ? openIn(asks, parameter) : null;
  });

  constructor(shell: Shell, lists: ObjectLists) {
    this.#shell = shell;
    this.lists = lists;
    // The abilities of its heroes are those of the map's objects, and the AIs in the map are among its imported files. A save
    // leaves the version, and nothing changed.
    const now = () => {
      const { ai, objects, imports } = this.#shell.map?.state.parts ?? {};
      return [ai?.version, ai?.changes, objects?.version, imports?.version, this.#opened].join();
    };
    this.#entries = new FromMap(shell, now, () => messages.list());
    this.#views = new FromMap(shell, now, messages.view);
    this.#types = new FromMap(shell, ["objects"], messages.types);
    this.#functions = new FromMap(shell, [], () => messages.functions());
    this.#choices = new FromMap(shell, now, messages.choices);
    this.#uses = new FromMap(shell, ["imports", "triggers"], files.uses);
  }

  /** Why there is nothing to show; "" when there is. */
  get problem(): string {
    const id = this.entry?.id;
    return this.#entries.problem({}) || (id === undefined ? "" : this.#views.problem({ id }));
  }

  /** Whether the AI can only be looked at; its entry says why. */
  get readOnly(): boolean {
    return this.entry === null || this.entry.problem !== null;
  }

  /** The list as the core names it, for what is done to its lines; null when nothing can be. */
  get place(): AiPlace | null {
    const { list, readOnly } = this;
    if (readOnly || list === null) return null;
    return { list, group: this.groupIndex };
  }

  /** The place of the group that is opened. */
  get groupIndex(): number {
    return Math.max(0, this.ai?.groups.findIndex(({ id }) => id === this.group?.id) ?? 0);
  }

  keyOf(command: string): string {
    return this.#shell.keyOf(command);
  }

  /** Waits for an edit until the page shows it, and says it when the core refused it. True when it worked. */
  async edit(edit: Promise<unknown>): Promise<boolean> {
    try {
      await edit;
      await this.#caughtUp();
      return true;
    } catch (error) {
      this.#shell.say(errorText(error), { warn: true });
      return false;
    }
  }

  async #caughtUp(): Promise<void> {
    await this.#entries.caughtUp({});
    const id = this.entry?.id;
    if (id !== undefined) await this.#views.caughtUp({ id });
  }

  /** The names of what starts the AI's script, as triggers do; null until that is there, and outside the map. */
  get starters(): string[] | null {
    const script = this.ai?.script;
    const uses = script ? this.#uses.get({ paths: [script.path] }) : null;
    return uses && namesOf(uses);
  }

  /** Changes the AI that is picked. */
  change(make: (id: string) => Promise<unknown>): Promise<boolean> {
    const { entry } = this;
    return entry ? this.edit(make(entry.id)) : Promise.resolve(false);
  }

  // Conditions: those with a name, and the own one of a line.

  /** What a condition can ask; empty until that is there. */
  get functions(): FunctionEntry[] {
    return this.#functions.get({}) ?? [];
  }

  #inCondition(path: string): InCondition | null {
    const { entry, place, line } = this;
    return entry && place && line !== null ? { id: entry.id, place, index: line, path } : null;
  }

  /** What a parameter of the condition can be set to; null until it is there. */
  choicesOf(path: string): ParameterChoices | null {
    const asked = this.#inCondition(path);
    return asked && this.#choices.get(asked);
  }

  /** Why the core cannot say what it can be set to; "" when it can. */
  choicesProblem(path: string): string {
    const asked = this.#inCondition(path);
    return asked ? this.#choices.problem(asked) : "";
  }

  /** Has the condition ask something else, or nothing for "", and opens its first parameter that has no value yet. */
  readonly setFunction = async (name: string): Promise<void> => {
    const { place, line: index } = this;
    if (!place || index === null) return;
    if (await this.change((id) => messages.setFunction({ id, place, index, name }))) {
      this.#openFirst();
    }
  };

  #openFirst(): void {
    const parameters = this.asked?.asks ? parametersOf(this.asked.asks) : [];
    const first = parameters.find(({ kind }) => kind === "none") ?? parameters[0];
    if (first) this.openParameter(first.path);
    else this.here.parameter = null;
  }

  /** Opens a parameter by its path. */
  readonly openParameter = (path: string): void => {
    const own = this.asked?.asks?.path;
    if (own === undefined) return;
    this.here.parameter = path.slice(own.length + 1);
    this.#asksFor = "value";
  };

  /** Goes back to the parameter around the one that is open, or closes the outermost. */
  readonly leaveParameter = (): void => {
    const around = this.parameter?.around.at(-1)?.path;
    if (around) this.openParameter(around);
    else this.here.parameter = null;
  };

  /** Gives why the core refused the value, or null. */
  async setParameter(path: string, kind: ParameterKind, value: string): Promise<string | null> {
    const asked = this.#inCondition(path);
    if (!asked) return null;
    try {
      await messages.setParameter({ ...asked, kind, value });
      await this.#caughtUp();
      return null;
    } catch (error) {
      return errorText(error);
    }
  }

  /** Puts the cursor in the name of the condition selected. */
  askName(): void {
    this.#shell.unfold("inspector");
    this.#asksFor = "name";
  }

  /** Puts the cursor in a box, once the user asked for it. */
  #takes(what: "name" | "value", box: HTMLInputElement | HTMLTextAreaElement): void {
    if (this.#asksFor !== what) return;
    this.#asksFor = null;
    box.focus();
    box.select();
  }

  readonly nameBox = (box: HTMLInputElement | HTMLTextAreaElement): void =>
    this.#takes("name", box);
  readonly valueBox = (box: HTMLInputElement | HTMLTextAreaElement): void =>
    this.#takes("value", box);

  // Going somewhere.

  /** Shows a part of an AI, or of the one that is picked. */
  readonly show = (section: Section, group: number | null = null, ai?: string): void => {
    const { here } = this;
    // What is typed is for the AI that shows still.
    sendTyped();
    here.ai = ai ?? this.entry?.id ?? null;
    here.section = section;
    here.group = group;
    here.finds = "";
    this.select([]);
    this.#visit();
  };

  #visit(): void {
    const { section, group, ai } = this.here;
    if (ai === null) return;
    this.#shell.visit({
      key: `ai:${ai}:${section}:${group ?? ""}`,
      name: () => {
        const opened = this.ai?.groups.find(({ id }) => id === group)?.name;
        const name = this.entries?.find(({ id }) => id === ai)?.name ?? fileOf(ai);
        return `${name} · ${opened ?? sectionNames[section]}`;
      },
      note: "",
      show: () => this.show(section, group, ai),
    });
  }

  // Selecting lines.

  readonly select = (lines: readonly number[], at = lines.at(-1) ?? 0): void => {
    this.here.lines = [...new Set(lines)].sort((one, other) => one - other);
    this.here.at = at;
    this.here.parameter = null;
    this.#asksFor = null;
  };

  /** Selects a line as a click or an arrow does: with Shift all up to it, with Ctrl it is added or taken away. */
  readonly pick = (line: number, { shift = false, ctrl = false } = {}): void => {
    const { at } = this.here;
    if (shift) {
      const [from, to] = [Math.min(at, line), Math.max(at, line)];
      const lines = Array.from({ length: to - from + 1 }, (_, by) => from + by);
      this.select(lines, at);
    } else if (ctrl) {
      const others = this.lines.filter((each) => each !== line);
      this.select(others.length < this.lines.length ? others : [...others, line], line);
    } else {
      this.select([line]);
    }
  };

  /** The place that a new line gets: after those selected, else at the end. */
  get end(): number {
    return (this.lines.at(-1) ?? this.rows.length - 1) + 1;
  }

  // The AI's lists.

  /** Adds a line after the one selected, and selects it. */
  async add(make: (id: string, index: number) => Promise<unknown>): Promise<void> {
    const { end } = this;
    if (!(await this.change((id) => make(id, end)))) return;
    this.select([end]);
    if (this.list === "conditions") {
      this.#openFirst();
      this.askName();
    }
  }

  /** Takes the lines selected away. Conditions that lines have are asked about first. */
  readonly remove = async (sure = false): Promise<void> => {
    const { place, lines } = this;
    const [first] = lines;
    if (!place || first === undefined) return;
    this.here.deleting = !sure && this.usesOfChosen > 0;
    if (this.here.deleting) return;
    if (await this.change((id) => messages.remove({ id, place, indexes: [...lines] }))) {
      const next = Math.min(first, this.rows.length - 1);
      this.select(next < 0 ? [] : [next]);
    }
  };

  /** How many lines have the conditions that are selected. */
  get usesOfChosen(): number {
    if (this.list !== "conditions") return 0;
    return this.lines.reduce((sum, line) => sum + (this.ai?.conditions[line]?.uses ?? 0), 0);
  }

  /** Takes a group away by its number, and its waves with it. */
  async removeGroup(group: number): Promise<void> {
    const at = this.ai?.groups.findIndex(({ id }) => id === group) ?? -1;
    if (at < 0) return;
    const place = { list: "groups", group: 0 } as const;
    await this.change((id) => messages.remove({ id, place, indexes: [at] }));
  }

  readonly duplicate = async (): Promise<void> => {
    const { place, lines, end } = this;
    if (!place || lines.length === 0) return;
    if (await this.change((id) => messages.duplicate({ id, place, indexes: [...lines] }))) {
      this.select(lines.map((_, by) => end + by));
    }
  };

  /** Puts the lines selected before the one at a place. */
  readonly moveTo = async (to: number): Promise<void> => {
    const { place, lines } = this;
    if (!place || lines.length === 0) return;
    const first = to - lines.filter((line) => line < to).length;
    if (lines.every((line, by) => line === first + by)) return;
    if (await this.change((id) => messages.move({ id, place, indexes: [...lines], to }))) {
      this.select(lines.map((_, by) => first + by));
    }
  };

  /** The one line that is selected; null for none or several. */
  get line(): number | null {
    return this.lines.length === 1 ? (this.lines[0] ?? null) : null;
  }

  /** Opens the group on a line of the list of them. */
  openGroup(line: number): void {
    const group = this.list === "groups" ? this.ai?.groups[line] : undefined;
    if (group) this.show("groups", group.id);
  }

  /** Gives a group, by its place, another name; null leaves it. */
  readonly renamed = async (index: number, name: string | null): Promise<void> => {
    this.here.renaming = null;
    if (name?.trim()) await this.change((id) => messages.setGroupName({ id, index, name }));
  };

  /** Moves the lines selected one up or down. */
  readonly moveBy = async (by: 1 | -1): Promise<void> => {
    const [first, last] = [this.lines[0], this.lines.at(-1)];
    if (first === undefined || last === undefined) return;
    const to = by < 0 ? first - 1 : last + 2;
    if (to >= 0 && to <= this.rows.length) await this.moveTo(to);
  };

  canMove(by: 1 | -1): boolean {
    if (!this.place || this.lines.length === 0) return false;
    return by < 0 ? this.lines[0] !== 0 : this.lines.at(-1) !== this.rows.length - 1;
  }

  /** Gives the AI another race, which starts most of it anew. */
  readonly setRace = async (race: AiRace): Promise<void> => {
    this.here.race = null;
    await this.change((id) => messages.setRace({ id, race }));
  };

  // Files.

  readonly open = (): Promise<boolean> => this.#opens(messages.open({}));

  /** Makes a new AI in the map. */
  readonly create = (race: AiRace): Promise<boolean> => this.#opens(messages.create({ race }));

  /** Puts the AI of a file into the map, and goes on with that one. A file that is there is asked about first. */
  readonly addToMap = async (entry = this.entry, replace = false): Promise<void> => {
    sendTyped();
    this.here.adding = null;
    if (entry && !entry.inMap)
      await this.#opens(messages.addToMap({ id: entry.id, replace }), entry);
  };

  /** Gives the AI another path in the map. What starts its script follows. */
  readonly setPath = (path: string): Promise<boolean> => {
    const id = this.entry?.id;
    return id === undefined ? Promise.resolve(false) : this.#opens(messages.setPath({ id, path }));
  };

  /** Makes the script of the AI anew, whatever is there. */
  readonly writeScript = (): Promise<boolean> => this.change((id) => messages.writeScript({ id }));

  /** Takes an AI from the map, with its script. One that something starts is asked about first. */
  readonly removeFromMap = async (entry: AiEntryView, sure = false): Promise<void> => {
    this.here.removing = null;
    if (!sure) {
      const starters = await this.#startersOf(entry.id);
      if (starters.length > 0) {
        this.here.removing = { entry, starters };
        return;
      }
    }
    await this.edit(messages.removeFromMap({ id: entry.id }));
  };

  /** What starts the script of an AI in the map; nothing when the core cannot say it, as of one that it cannot read. */
  async #startersOf(id: string): Promise<string[]> {
    try {
      const { script } = await messages.view({ id });
      return script ? namesOf(await files.uses({ paths: [script.path] })) : [];
    } catch {
      return [];
    }
  }

  /** Saves the AI in another file, and goes on with that. */
  readonly copy = async (): Promise<void> => {
    const { entry } = this;
    sendTyped();
    if (entry) await this.#opens(messages.copy({ id: entry.id }));
  };

  /** Goes on with the AI that a message gives. True when there is one. */
  async #opens(
    opening: Promise<string | null>,
    adding: AiEntryView | null = null,
  ): Promise<boolean> {
    try {
      const id = await opening;
      if (id === null) return false;
      this.#opened++;
      await this.#entries.caughtUp({});
      this.show(this.here.section, null, id);
      return true;
    } catch (error) {
      if (adding && isRefusal(error, "pathTaken")) this.here.adding = adding;
      else this.#shell.say(errorText(error), { warn: true });
      return false;
    }
  }

  readonly exportScript = async (): Promise<void> => {
    const { entry } = this;
    sendTyped();
    if (!entry) return;
    try {
      const path = await messages.exportScript({ id: entry.id });
      if (path !== null) this.#shell.say(t("ai.exported", { path }));
    } catch (error) {
      this.#shell.say(errorText(error), { warn: true });
    }
  };

  /** Closes a file. One with changes that are not saved is asked about first. */
  readonly close = async (entry: AiEntryView, discard = false): Promise<void> => {
    this.here.closing = null;
    try {
      await messages.close({ id: entry.id, discard });
      this.#opened++;
    } catch (error) {
      if (isRefusal(error, "aiUnsaved")) this.here.closing = entry;
      else this.#shell.say(errorText(error), { warn: true });
    }
  };

  /** Whether the AI is in a file beside the map, which can be put into it. */
  get canAdd(): boolean {
    return this.entry !== null && !this.entry.inMap;
  }
}

function namesOf(uses: readonly ImportUses[]): string[] {
  return [...new Set(uses.flatMap((each) => each.uses).map(({ name, file }) => name || file))];
}

/** The name of a file, without the folders it is in. */
export function fileOf(path: string): string {
  return path.split(/[\\/]/).at(-1) ?? path;
}
