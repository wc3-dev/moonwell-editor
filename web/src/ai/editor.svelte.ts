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
import { PerMap, type Place, type Shell, sendTyped, tried } from "../controls/index.ts";
import type { ObjectLists } from "../lists/index.ts";
import type { SharedCode } from "../scripts/index.ts";
import { Folding } from "../values/index.ts";
import { AiFiles } from "./aiFiles.svelte.ts";
import { AiScripts } from "./aiScripts.svelte.ts";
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
  readonly scripts: AiScripts;
  readonly lines = new Lines(this);
  readonly condition: Condition;
  /** Which sections of the inspector are open. */
  readonly folding = new Folding();
  readonly #shell: Shell;
  readonly #entries: FromMap<object, AiEntryView[]>;
  readonly #views: FromMap<{ id: string }, AiView>;
  readonly #types: FromMap<{ race: AiRace }, AiTypes>;
  #last: { here: Here; view: AiView | null; number: number | null } | null = null;

  readonly #map = $derived.by(() => this.#shell.map?.id);
  readonly #here = new PerMap(() => new Here());

  /** What the user has picked here. Another map starts anew. */
  readonly here: Here = $derived.by(() => this.#here.of(this.#map));

  /** Every AI there is; null until they are there. */
  readonly entries: AiEntryView[] | null = $derived.by(() => {
    const entries = this.#entries.get({});
    if (entries) this.here.numbers.follow(entries.map(({ id }) => id));
    return entries;
  });

  /** The one that is picked, or was before when that is gone, or the first; null for none, and while a script shows. */
  readonly entry: AiEntryView | null = $derived.by(() => {
    const { entries, here } = this;
    if (!entries || this.scripts.shown !== null) return null;
    const picked = here.ais.findLast((ai) => this.entryOf(ai) !== null) ?? here.numbers.first;
    return this.entryOf(picked);
  });

  /** The part of it that is picked. Of another one than was picked, as that is gone, it is the first. */
  readonly section: Section = $derived.by(() => {
    const { ais, section } = this.here;
    const picked = ais.at(-1);
    const isGone = this.entries !== null && picked !== undefined && !this.entryOf(picked);
    return isGone ? "general" : section;
  });

  /**
   * All that it has. Until that is there it is the one before, so the page does not blink; what is edited is that one until then,
   * as `change` has it.
   */
  readonly ai: AiView | null = $derived.by(() => this.#view?.view ?? null);

  /** The same with its number. */
  readonly #view = $derived.by(() => {
    const { here } = this;
    const id = this.entry?.id;
    // While the list is an older one, the AI may have another path since, and the core knows none at this one.
    const isListed = id !== undefined && this.#entries.now({}) !== null;
    const view = isListed ? this.#views.get({ id }) : null;
    if (id === undefined || view || (isListed && this.#views.problem({ id }))) {
      this.#last = { here, view, number: id === undefined ? null : here.numbers.of(id) };
    }
    return this.#last?.here === here ? this.#last : null;
  });

  /** What the types and conditions of the AI are called. */
  readonly names: Names | null = $derived.by(() => this.ai && new Names(this.ai, this.lists));

  /** What the AI's race has; null until it is there. */
  readonly types: AiTypes | null = $derived.by(
    () => this.ai && this.#types.get({ race: this.ai.entry.race }),
  );

  /** The group that is opened; null while the list of them shows. */
  readonly group: AiGroupView | null = $derived.by(() => {
    const { here, section } = this;
    const { group } = here;
    return (section === "groups" && this.ai?.groups.find(({ id }) => id === group)) || null;
  });

  /** The list on the stage; null for a part that is none. */
  readonly list: AiList | null = $derived.by(() => {
    const { section } = this;
    if (section === "general" || section === "heroes") return null;
    return this.group ? "units" : section;
  });

  /** What the stage shows: the AI, whatever its path is by now, the part of it, and the group that is opened. */
  readonly spot: string = $derived.by(() => {
    const { group, here, section, shown } = this;
    return [shown && here.numbers.of(shown.id), section, group?.id].join(" ");
  });

  constructor(shell: Shell, lists: ObjectLists, code: SharedCode) {
    this.#shell = shell;
    this.lists = lists;
    this.files = new AiFiles(this, shell);
    this.scripts = new AiScripts(this, shell, code);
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
    // The AI that was picked last shows until the core has answered.
    if (id === undefined || this.ai) return this.#entries.problem({});
    return this.#views.problem({ id });
  }

  /** The AI that shows, which is the one before while the one that is picked loads; null for none. */
  get shown(): AiEntryView | null {
    if (!this.ai) return this.entry;
    // It can have another path since.
    return this.entryOf(this.#view?.number ?? null) ?? this.ai.entry;
  }

  /** The AI with a number (`Here.numbers`), whatever its path is by now. */
  entryOf(number: number | null): AiEntryView | null {
    return this.entries?.find(({ id }) => this.here.numbers.of(id) === number) ?? null;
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
  async change(make: (id: string) => Promise<unknown>): Promise<boolean> {
    let { shown } = this;
    if (shown && this.files.moving) shown = await this.files.moved(shown);
    return shown !== null && this.edit(make(shown.id));
  }

  /** Something that says whether the page still shows what it does now, for what comes after an edit. */
  staying(): () => boolean {
    const now = () => [this.here, this.spot, this.here.section, this.here.group];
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
  readonly show = (section: Section, group: number | null = null, ai = this.entry?.id): void =>
    this.#show(section, group, ai === undefined ? null : this.here.numbers.of(ai));

  #show(section: Section, group: number | null, ai: number | null): void {
    const { entry, here } = this;
    // What is typed is for the AI that shows still.
    sendTyped();
    const before = entry ? [here.numbers.of(entry.id)] : [];
    const picked = ai === null ? before : [...before, ai];
    here.ais = [...here.ais.filter((each) => !picked.includes(each)), ...new Set(picked)];
    here.script = null;
    here.section = section;
    here.group = group;
    here.finds = "";
    this.lines.select([]);
    if (ai !== null) this.#shell.visit(this.#placeOf(section, group, ai));
  }

  /** The script or the part of an AI that shows, as a place to go back to; null while there is neither. */
  readonly placeNow = (): Place | null => {
    const { entry, here, scripts, section } = this;
    if (scripts.shown !== null) return scripts.placeOf(scripts.shown);
    if (!entry) return null;
    const group = section === "groups" ? here.group : null;
    return this.#placeOf(section, group, here.numbers.of(entry.id));
  };

  #placeOf(section: Section, group: number | null, ai: number): Place {
    let opened: string | undefined;
    // The groups of the AI that shows are all that the page knows: of another one it is the name from before.
    const nameOfGroup = () => {
      const shows = this.shown === this.entryOf(ai);
      if (this.ai && shows) opened = this.ai.groups.find(({ id }) => id === group)?.name;
      return opened;
    };
    nameOfGroup();
    return {
      key: `ai:${ai}:${section}:${group ?? ""}`,
      name: () => {
        const entry = this.entryOf(ai);
        const name = entry?.name || fileOf(entry?.id ?? "");
        return `${name} · ${nameOfGroup() ?? sectionNames[section]}`;
      },
      note: "",
      there: () => this.entries === null || this.entryOf(ai) !== null,
      show: () => this.#show(section, group, ai),
    };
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
