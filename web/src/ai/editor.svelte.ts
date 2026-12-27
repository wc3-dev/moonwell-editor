import {
  type AiEntryView,
  type AiGroupView,
  type AiList,
  type AiPlace,
  type AiRace,
  type AiTypes,
  type AiView,
  FromMap,
  part,
} from "../bridge/index.ts";
import { type Shell, sendTyped, tried } from "../controls/index.ts";
import type { ObjectLists } from "../lists/index.ts";
import { AiFiles } from "./aiFiles.svelte.ts";
import { Condition } from "./condition.svelte.ts";
import { Here } from "./here.svelte.ts";
import { Lines } from "./lines.svelte.ts";
import { Names } from "./rows.ts";
import { type Section, sectionNames } from "./texts.ts";

const messages = part("ai");

/** The AI editor: the AIs of the open map and of files beside it, and the parts of the one that is picked. */
export class AiEditor {
  readonly lists: ObjectLists;
  readonly files: AiFiles;
  readonly lines = new Lines(this);
  readonly condition: Condition;
  readonly #shell: Shell;
  readonly #entries: FromMap<object, AiEntryView[]>;
  readonly #views: FromMap<{ id: string }, AiView>;
  readonly #types: FromMap<{ race: AiRace }, AiTypes>;
  #last: { here: Here; view: AiView | null } | null = null;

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

  /**
   * All that it has. Until that is there it is the one before, so the page does not blink; what is edited is that one until then,
   * as `change` has it.
   */
  readonly ai: AiView | null = $derived.by(() => {
    const { here } = this;
    const id = this.entry?.id;
    const view = id === undefined ? null : this.#views.get({ id });
    if (id === undefined || view || this.#views.problem({ id })) this.#last = { here, view };
    return this.#last?.here === here ? this.#last.view : null;
  });

  /** What the types and conditions of the AI are called. */
  readonly names: Names | null = $derived.by(() => this.ai && new Names(this.ai, this.lists));

  /** What the AI's race has; null until it is there. */
  readonly types: AiTypes | null = $derived.by(
    () => this.ai && this.#types.get({ race: this.ai.entry.race }),
  );

  /** The group that is opened; null while the list of them shows. */
  readonly group: AiGroupView | null = $derived.by(() => {
    const { section, group } = this.here;
    return (section === "groups" && this.ai?.groups.find(({ id }) => id === group)) || null;
  });

  /** The list on the stage; null for a part that is none. */
  readonly list: AiList | null = $derived.by(() => {
    const { section } = this.here;
    if (section === "general" || section === "heroes") return null;
    return this.group ? "units" : section;
  });

  constructor(shell: Shell, lists: ObjectLists) {
    this.#shell = shell;
    this.lists = lists;
    this.files = new AiFiles(this, shell);
    // The abilities of its heroes are those of the map's objects, and the AIs in the map are among its imported files. A save
    // leaves the version, and nothing changed.
    const now = () => {
      const { ai, objects, imports } = this.#shell.map?.state.parts ?? {};
      const { opened } = this.files;
      return [ai?.version, ai?.changes, objects?.version, imports?.version, opened].join();
    };
    this.#entries = new FromMap(shell, now, () => messages.list());
    this.#views = new FromMap(shell, now, messages.view);
    this.#types = new FromMap(shell, ["objects"], messages.types);
    this.condition = new Condition(this, shell, now);
  }

  /** Why there is nothing to show; "" when there is. */
  get problem(): string {
    const id = this.entry?.id;
    return this.#entries.problem({}) || (id === undefined ? "" : this.#views.problem({ id }));
  }

  /** The AI that shows, which is the one before while the one that is picked loads; null for none. */
  get shown(): AiEntryView | null {
    return this.ai?.entry ?? this.entry;
  }

  /** Whether the AI that shows can only be looked at; its entry says why. */
  get readOnly(): boolean {
    return this.shown === null || this.shown.problem !== null;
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
  edit(edit: Promise<unknown>): Promise<boolean> {
    return tried(this.#shell, async () => {
      await edit;
      await this.caughtUp();
    });
  }

  /** Waits until the page has the AIs as they are now, and the one that is picked. */
  async caughtUp(): Promise<void> {
    await this.haveEntries();
    const id = this.entry?.id;
    if (id !== undefined) await this.#views.caughtUp({ id });
  }

  /** The same without what is in the one that is picked. */
  async haveEntries(): Promise<void> {
    await this.#entries.caughtUp({});
  }

  /** Changes the AI that shows. */
  change(make: (id: string) => Promise<unknown>): Promise<boolean> {
    const { shown } = this;
    return shown ? this.edit(make(shown.id)) : Promise.resolve(false);
  }

  /** Something that says whether the page still shows what it does now, for what comes after an edit. */
  staying(): () => boolean {
    const now = () => [this.here, this.shown?.id, this.here.section, this.here.group];
    const before = now();
    return () => now().every((each, at) => each === before[at]);
  }

  /** Gives the AI another race, which starts most of it anew. */
  readonly setRace = async (race: AiRace): Promise<void> => {
    this.here.race = null;
    await this.change((id) => messages.setRace({ id, race }));
  };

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
    this.lines.select([]);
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

  // Groups.

  /** Opens the group on a line of the list of them. */
  openGroup(line: number): void {
    const group = this.list === "groups" ? this.ai?.groups[line] : undefined;
    if (group) this.show("groups", group.id);
  }

  /** Has the user type another name for a group, by its number, in the contents. */
  renameGroup(group: number): void {
    this.#shell.unfold("contents");
    this.here.renaming = group;
  }

  /** Gives a group, by its place, another name; null leaves it. */
  readonly renamed = async (index: number, name: string | null): Promise<void> => {
    this.here.renaming = null;
    if (name?.trim()) await this.change((id) => messages.setGroupName({ id, index, name }));
  };

  /** Takes a group away by its number, and its waves with it. */
  async removeGroup(group: number): Promise<void> {
    const at = this.ai?.groups.findIndex(({ id }) => id === group) ?? -1;
    if (at < 0) return;
    const place = { list: "groups", group: 0 } as const;
    await this.change((id) => messages.remove({ id, place, indexes: [at] }));
  }
}

/** The name of a file, without the folders it is in. */
export function fileOf(path: string): string {
  return path.split(/[\\/]/).at(-1) ?? path;
}
