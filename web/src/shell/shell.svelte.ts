import { untrack } from "svelte";
import { errorText, onLost } from "../bridge/index.ts";
import type {
  AreaName,
  Command,
  CompositeMaker,
  Console,
  Fact,
  MenuItem,
  MenuName,
  Notice,
  Opened,
  Page,
  PageSubject,
  Place,
  SettingsTab,
  Shell,
  Subject,
} from "../controls/index.ts";
import { nameWithKey, PerMap, sendTyped, t } from "../controls/index.ts";
import { hotkeyIds, settings } from "../settings/index.ts";
import { Areas } from "./areas.svelte.ts";
import { foldCommands, folds, ownCommands } from "./commands.ts";
import { Composite } from "./compositeMap/composite.svelte.ts";
import { Frame } from "./frame.svelte.ts";
import { GameData } from "./gameData.svelte.ts";
import { History, type Visit } from "./history.svelte.ts";
import { areOfUser, keysOf } from "./hotkeys.ts";
import { keysOfPress, shownKey } from "./keys.ts";
import { mapFacts } from "./mapFacts.ts";
import { placeOf } from "./names.ts";
import { type PreferencePart, Preferences } from "./preferences.svelte.ts";
import { isSamePath, Recent } from "./recent.svelte.ts";
import { Session } from "./session.svelte.ts";
import { Updates } from "./updates.svelte.ts";

/** The commands of the shell that count beside a subject's settings too: the map changes there as on a page. */
const besideSettings: ReadonlySet<string> = new Set(["undo", "redo", "save"]);

/** The shell's own dialogs. */
export type Shown =
  | "settings"
  | "about"
  | "alpha"
  | "palette"
  | "newMap"
  | "compositeMap"
  | "compositeOpenMap";

/**
 * Everything around the subjects' pages: the window, the open map, the game's data, the commands and their keys, and the
 * messages in the status bar. The subjects plug into it (`Subject`), and it knows none of them by name.
 */
export class EditorShell implements Shell {
  readonly game = new GameData((folder, error) =>
    this.say(t("notice.gameFailed", { folder, error }), { warn: true }),
  );
  readonly history = new History(() => this.opened);
  readonly session: Session;
  readonly frame: Frame;
  readonly updates = new Updates();
  readonly subjects: Subject[];
  readonly console: Console | null;
  readonly recent = new Recent();
  /** The maps that are pieced together, which stay when their dialog is closed. */
  readonly composite = new Composite();
  /** And those that are added to the open one. */
  readonly #toOpen = new PerMap(() => new Composite());
  readonly areas = new Areas(() => this.page?.id ?? "");
  // The subjects whose pages the user went to last, on the map and on the campaign.
  #picked = $state.raw<Partial<Record<Opened, PageSubject>>>({});
  /** The one whose page shows: a campaign has other pages than a map. */
  readonly current: PageSubject | undefined = $derived.by(
    () => this.#picked[this.opened] ?? this.pages[0],
  );
  /** What the window of the settings has: the preferences, and what the subjects have settings of. */
  readonly settingsTabs: readonly SettingsTab[];
  readonly preferences = new Preferences(this);
  /** The tab that the user asked for. Without a map there is only that of the preferences. */
  #tab = $state.raw<SettingsTab>(this.preferences);
  readonly settingsTab: SettingsTab = $derived.by(() =>
    this.#tab.ready?.() === false ? this.preferences : this.#tab,
  );
  /** The dialog that is open; the notice the editor opens with, until the settings turn it off. */
  dialog = $state.raw<Shown | null>(settings.alphaNotice ? "alpha" : null);
  notice = $state.raw<({ text: string } & Notice) | null>(null);
  /** Why the page cannot talk to the core; "" when it can. */
  problem = $state("");
  /** The commands that count on every page. */
  readonly commands: Command[];
  readonly #ofPages: ReadonlySet<Command>;
  /** What the commands are for that are not for everything. */
  readonly #of: ReadonlyMap<Command, Opened>;
  // The map the program was started with comes before any the user picks.
  #started = $state(false);
  #timer: ReturnType<typeof setTimeout> | undefined;

  /**
   * @param subjects Makes the subjects, which are handed the shell.
   * @param console Makes the console.
   */
  constructor(subjects: (shell: Shell) => Subject[], console?: (shell: Shell) => Console) {
    this.session = new Session(this.say, {
      leaves: () => this.history.leave(),
      opened: (another) => {
        if (another) {
          this.history.forget(this.opened);
          if (this.current) this.#arrive(this.current);
        }
        this.recent.opened(this.map?.info);
      },
      closed: (of) => this.history.forget(of),
      beforeSave: this.beforeSave,
    });
    this.frame = new Frame(this.session.mayClose);
    this.subjects = subjects(this);
    this.settingsTabs = [
      this.preferences,
      ...this.subjects.flatMap(({ settings }) => settings ?? []),
    ];
    this.console = console?.(this) ?? null;
    this.#ofPages = new Set(
      this.subjects.flatMap(({ commands, everywhere = [] }) => [...commands, ...everywhere]),
    );
    this.commands = [
      ...ownCommands(this),
      ...this.subjects.flatMap(({ everywhere }) => everywhere ?? []),
      ...this.subjects.filter(hasPage).map(this.#showing),
      ...foldCommands(this),
      ...(this.console?.commands ?? []),
    ];
    this.#of = new Map(
      [
        ...this.commands.map((command) => [command, command.of] as const),
        ...this.subjects.flatMap(({ of, commands, everywhere = [] }) =>
          [...commands, ...everywhere].map((command) => [command, command.of ?? of] as const),
        ),
      ].filter((each): each is [Command, Opened] => each[1] !== undefined),
    );
    onLost(() => {
      this.problem = t("error.lost");
    });
    // What a page shows can be there only once the core has answered.
    $effect.root(() => {
      $effect(() => {
        const place = this.history.isBare ? this.page?.place?.() : null;
        if (place) untrack(() => this.history.settle(place));
      });
    });
  }

  #showing = (subject: PageSubject): Command => ({
    id: subject.page.id,
    name: t("command.showPage", { page: subject.page.name }),
    keys: subject.page.keys ?? [],
    menu: "view.1",
    ready: () =>
      this.canGoTo(subject) && (this.current !== subject || this.opened !== placeOfPage(subject)),
    run: () => this.goTo(subject),
  });

  /** Those that the switch at the top has: the map's pages and, last, the campaign's own, whichever of the two the user is at. */
  get switched(): PageSubject[] {
    const all = this.subjects.filter(hasPage);
    return [
      ...all.filter(({ of }) => of !== "campaign"),
      ...all.filter(({ of }) => of === "campaign"),
    ];
  }

  /** Whether the switch at the top can go to a subject's page: also to where a map or a campaign would be, to open one there. */
  canGoTo(subject: PageSubject): boolean {
    if (!this.#hasGame) return false;
    if (placeOfPage(subject) !== this.opened) return !this.opening;
    return this.opened === "campaign" || this.map !== null;
  }

  /** Whether the switch at the top is at a subject: at that of the campaign on every page that is about the campaign. */
  isAt(subject: PageSubject): boolean {
    if (this.opened === "campaign") return subject.of === "campaign";
    return this.page !== null && this.current === subject;
  }

  /** Goes to a subject's page as the switch at the top has it: of what a map and a campaign both have, it is the map's. */
  readonly goTo = (subject: PageSubject): void => {
    const of = placeOfPage(subject);
    if (of === this.opened) this.#go(subject);
    else void this.#cross(of, subject);
  };

  /** Goes to a subject's page on the other one of the two that can be open. */
  async #cross(of: Opened, subject: PageSubject): Promise<void> {
    if (!(await this.#turn(of))) return;
    this.#picked = { ...this.#picked, [of]: subject };
    this.#arrive(subject);
  }

  /** Brings the user to the map or to the campaign. Where none is open, that is the campaign that the open map is in. */
  async #turn(of: Opened): Promise<boolean> {
    const own = this.map?.info.campaign;
    if (of === "campaign" && own && !this.session.opened(of)) await this.session.open(own);
    else await this.session.turn(of);
    return this.opened === of;
  }

  /**
   * Shows a subject's page, to which back goes from the next one.
   * @param passing Whether the user is on the way to something on it, which will be the place.
   */
  #go(subject: PageSubject | undefined, passing = false): void {
    if (!subject || subject === this.current) return;
    sendTyped();
    this.#arrive(subject, passing);
    this.#picked = { ...this.#picked, [this.opened]: subject };
  }

  /** What a page shows is a place that the user is at now; the page itself where that is nothing in particular. */
  #arrive(subject: PageSubject, passing = false): void {
    if (!this.map) return;
    const { page } = subject;
    const shown = page.place?.();
    const place = shown ?? {
      key: page.id,
      name: () => page.name,
      note: "",
      show: () => {},
    };
    const standing = passing ? "passing" : shown ? undefined : "bare";
    this.history.visit({ place, subject, ...(standing && { standing }) });
  }

  /** Whether the user is at the map or at the campaign, be one open or not. */
  get opened(): Opened {
    return this.session.at;
  }

  #isFor({ of }: { of?: Opened }): boolean {
    return of === undefined || of === this.opened;
  }

  /** The subjects that are for the one that the user is at. */
  get #here(): Subject[] {
    return this.subjects.filter((subject) => this.#isFor(subject));
  }

  /** Those of them with a page, in the order of the switch between them; a campaign's own page comes first there. */
  get pages(): PageSubject[] {
    const all = this.#here.filter(hasPage);
    if (this.opened === "map") return all;
    return [...all.filter(({ of }) => of), ...all.filter(({ of }) => !of)];
  }

  get map() {
    return this.session.map;
  }

  get opening(): boolean {
    return this.session.opening;
  }

  /** Whether the game's data is there to show anything with, or on its way. */
  get #hasGame(): boolean {
    return this.game.view !== "missing" && this.game.view !== "failed";
  }

  /** The page that shows; null while no map is open, or the game's data is not there to show it with. */
  get page(): Page | null {
    return (this.map && this.#hasGame && this.current?.page) || null;
  }

  /** Whether the user is where a campaign would be, while none is open. */
  get lacksCampaign(): boolean {
    return this.opened === "campaign" && this.map === null && this.#hasGame;
  }

  get problems(): readonly string[] {
    return this.map?.info.problems ?? [];
  }

  get warnings(): readonly string[] {
    return this.session.warnings;
  }

  /** What of the open map is changed and not saved, as the subjects call it; "" for nothing. */
  get changed(): string {
    const { map } = this;
    const all = this.#here.map(({ changed }) => (map && changed?.(map.state)) || "");
    return all.filter(Boolean).join(", ");
  }

  get facts(): readonly Fact[] {
    const { map } = this;
    if (!map) return [];
    return [...mapFacts(map), ...this.#here.flatMap(({ facts }) => facts?.() ?? [])];
  }

  /** Whether the user can open a map now. */
  get canOpen(): boolean {
    return this.#started && this.game.view === "ready" && !this.session.busy;
  }

  /** Asks the core where things stand, and opens the map the program was started with. */
  async start(): Promise<void> {
    try {
      await Promise.all([this.frame.start(), this.game.start()]);
      await this.session.start();
      if (this.current) this.#arrive(this.current);
      await this.game.ready;
      if (!this.map) await this.session.openFirst();
      this.#started = true;
    } catch (error) {
      this.problem = errorText(error);
    }
  }

  readonly beforeSave = (): Promise<unknown> =>
    Promise.all(this.#here.map(({ beforeSave }) => beforeSave?.()));

  readonly openMap = (path: string): Promise<void> => this.session.open(path);

  say = (text: string, options: Notice = {}): void => {
    clearTimeout(this.#timer);
    this.notice = { text, ...options };
    this.#timer = setTimeout(() => (this.notice = null), (options.warn ? 10 : 6) * 1000);
  };

  visit = (place: Place): void => {
    this.history.visit({ place, subject: this.current });
  };

  show = (page: string): void => {
    this.#go(this.pages.find((subject) => subject.page.id === page) ?? this.current);
  };

  shows = (page: string): boolean => this.current?.page.id === page;

  /** Shows the page after the one that shows, or the one before for -1. */
  showNext(by: 1 | -1): void {
    const all = this.pages;
    const at = this.current ? all.indexOf(this.current) : -1;
    this.#go(all[(at + by + all.length) % all.length] ?? this.current);
  }

  /** Leaves only the stage of the page that shows and its toolbar, or brings back what was beside it. */
  readonly showStageOnly = (): void => {
    const { page } = this;
    if (!page) return;
    const areas = Object.values(folds).filter((area) => page[area] !== undefined);
    // The console is over the shelf.
    if (this.console?.open) {
      this.console.close();
      if (areas.every((area) => this.areas.isFolded(area))) return;
    }
    this.areas.foldAll(areas);
  };

  /** Folds an area away, or brings it back. The shelf comes in the place of the console that is over it. */
  readonly toggle = (area: AreaName): void => {
    if (area === "shelf" && this.console?.open) this.unfold(area);
    else this.areas.toggle(area);
  };

  readonly unfold = (area: AreaName): void => {
    if (area === "shelf") this.console?.close();
    this.areas.unfold(area);
  };

  get mapBeside(): Shell["mapBeside"] {
    return this.pages.find((subject) => subject.mapBeside)?.mapBeside ?? null;
  }

  get showObject(): Shell["showObject"] {
    const shows = this.pages.find((subject) => subject.showObject);
    if (!shows) return null;
    return (kind, id) => {
      this.#go(shows, true);
      shows.showObject?.(kind, id);
    };
  }

  get showSound(): Shell["showSound"] {
    const shows = this.pages.find((subject) => subject.showSound);
    if (!shows) return null;
    return (number) => {
      this.#go(shows, true);
      shows.showSound?.(number);
    };
  }

  get usedBy(): Shell["usedBy"] {
    const has = this.pages.find((subject) => subject.usedBy);
    const { usedBy } = has ?? {};
    if (!usedBy) return null;
    return {
      find: usedBy.find,
      show: (trigger) => {
        this.#go(has, true);
        usedBy.show(trigger);
      },
    };
  }

  get importer(): Shell["importer"] {
    return this.subjects.find((subject) => subject.importer)?.importer ?? null;
  }

  /** What adds other maps to the open one; null where nothing has its ground. */
  get compositeMaker(): CompositeMaker | null {
    return this.subjects.find((subject) => subject.compositeMaker)?.compositeMaker ?? null;
  }

  get openComposite(): Composite {
    return this.#toOpen.of(this.map?.id);
  }

  /** Goes a number of steps forward through the places the user has been to, or back when it is below 0. */
  walk = (by: number): void => {
    const visit = this.history.find(by);
    if (!visit) return;
    if (visit.of === this.opened) this.#return(visit);
    else {
      void this.session.turn(visit.of).then((there) => {
        if (there) this.#return(visit);
      });
    }
  };

  /** Goes to a place where the user has been before. */
  #return(visit: Visit): void {
    this.history.goTo(visit);
    // Its boxes go with the page that shows.
    if (visit.subject !== this.current) sendTyped();
    this.#picked = { ...this.#picked, [visit.of]: visit.subject };
    void visit.place.show();
  }

  readonly showSettings = (id: string | null): void => {
    // What is typed is for the tab that shows still.
    sendTyped();
    if (id === null) {
      if (this.dialog === "settings") this.dialog = null;
      return;
    }
    this.#tab = this.settingsTabs.find((tab) => tab.id === id) ?? this.preferences;
    this.dialog = "settings";
  };

  /** Opens the settings on a part of the preferences. Without one it is the first, or the one that showed while they are open. */
  showPreferences(part?: PreferencePart): void {
    if (part || this.dialog !== "settings") this.preferences.show(part ?? "general");
    this.showSettings(this.preferences.id);
  }

  /** A command that counts on every page, by its id. */
  command(id: string): Command {
    const found = this.commands.find((command) => command.id === id);
    if (!found) throw new Error(`The shell has no command ${id}.`);
    return found;
  }

  /** The first of a command's keys, as the page shows it; "" for none. */
  keyOf(id: string): string {
    const command = this.everyCommand.find((command) => command.id === id);
    return shownKey((command && keysOf(command)[0]) ?? "");
  }

  /** The name of a command that counts on every page, with its key. */
  nameWithKey(id: string): string {
    return nameWithKey(this, this.command(id).name, id);
  }

  /** Whether a command goes to somewhere in the settings. */
  #isToSettings(command: Command): boolean {
    const { id } = command;
    if (id === "settings" || id === "showHotkeys") return true;
    return this.subjects.some(
      ({ everywhere, settings }) => settings && everywhere?.includes(command),
    );
  }

  /** The commands that count in the window of the settings: what goes round in it, and what is for the subject whose tab shows. */
  get #inSettings(): Command[] {
    const subject = this.subjects.find(({ settings }) => settings === this.settingsTab);
    const counts = (command: Command) =>
      this.#isToSettings(command) || (subject !== undefined && besideSettings.has(command.id));
    return [...(subject?.commands ?? []), ...this.commands.filter(counts)];
  }

  /** The commands that count on the page that shows, or in the settings over it: those of its subject, then the shell's. */
  get #commandsHere(): Command[] {
    if (this.dialog === "settings") return this.#inSettings;
    const { page } = this;
    const counts = ({ id }: Command) => {
      const area = folds[id];
      return area === undefined || page?.[area] !== undefined;
    };
    const all = [...(page ? (this.current?.commands ?? []) : []), ...this.commands.filter(counts)];
    return all.filter((command) => this.#isFor({ of: this.#of.get(command) }));
  }

  /** What a menu has on the page that shows, by its groups. */
  menuOf(menu: MenuName): MenuItem[] {
    const groups = new Map<number, MenuItem[]>();
    for (const command of this.#commandsHere) {
      const { id, menu: place, name, run } = command;
      const [of, group] = place?.split(".") ?? [];
      if (of !== menu) continue;
      const items = groups.get(Number(group)) ?? [];
      items.push({ name, note: this.keyOf(id), off: !this.canRun(command), run });
      groups.set(Number(group), items);
    }
    if (menu === "file") groups.set(3, this.#recentMaps());
    return [...groups]
      .filter(([, items]) => items.length > 0)
      .sort(([one], [other]) => one - other)
      .flatMap(([, items], at) => (at === 0 ? items : ["line" as const, ...items]));
  }

  /** The maps opened last, but for the one that shows and those that are gone. */
  #recentMaps(): MenuItem[] {
    const open = this.map?.info.path ?? "";
    return (this.recent.maps ?? [])
      .filter(({ found, path }) => found && !isSamePath(path, open))
      .slice(0, 6)
      .map(({ path }) => {
        const { name, folder } = placeOf(path);
        return { name, under: folder, off: !this.canOpen, run: () => this.session.open(path) };
      });
  }

  /**
   * The command a key stands for. Of two that have it, it is the one that the user gave it, as a later version can have a key out of
   * the box that was free before. Else it is the one that comes first in the schema of `hotkeys.json`.
   */
  commandOf(key: string): Command | undefined {
    const having = inOrder(this.#commandsHere).filter((command) => keysOf(command).includes(key));
    return having.find(areOfUser) ?? having[0];
  }

  hasKey(press: KeyboardEvent): boolean {
    return keysOfPress(press).some((key) => {
      const command = this.commandOf(key);
      return command !== undefined && this.canRun(command);
    });
  }

  /** Whether a command has something to do now. Those of the pages have nothing while another map opens. */
  canRun(command: Command): boolean {
    if (this.opening && this.#ofPages.has(command)) return false;
    if (!this.#isFor({ of: this.#of.get(command) })) return false;
    return command.ready?.() ?? true;
  }

  /** What the command palette offers: everything that can run now. */
  offers(): Command[] {
    return inOrder(this.#commandsHere).filter(
      (command) => command.id !== "commandPalette" && this.canRun(command),
    );
  }

  /** Every command of the editor by where it counts: on every page, on more than one, or on one. */
  get commandGroups(): { name: string; commands: Command[] }[] {
    const pages = (command: Command) =>
      this.subjects.filter(({ commands }) => commands.some(({ id }) => id === command.id));
    const all = this.everyCommand.map((command) => ({ command, on: pages(command) }));
    const group = (name: string, has: (on: Subject[]) => boolean) => ({
      name,
      commands: all.filter(({ on }) => has(on)).map(({ command }) => command),
    });
    return [
      group(t("hotkeys.everywhere"), (on) => on.length === 0),
      group(t("hotkeys.severalPages"), (on) => on.length > 1),
      ...this.subjects.map((subject) =>
        group(
          subject.page?.name ?? subject.settings?.name ?? "",
          (on) => on.length === 1 && on[0] === subject,
        ),
      ),
    ].filter(({ commands }) => commands.length > 0);
  }

  /** Every command of the editor. */
  get everyCommand(): Command[] {
    return inOrder([this.commands, ...this.subjects.map(({ commands }) => commands)].flat());
  }

  /**
   * Another command that a key of this one stands for too, where only one of them can run. The pages do not get in each
   * other's way, as one shows at a time.
   */
  rivalOf(command: Command): Command | undefined {
    const keys = keysOf(command);
    const has = (commands: Command[]) => commands.some(({ id }) => id === command.id);
    const pages = this.subjects.map(({ commands }) => commands);
    const near = has(this.commands) ? pages : pages.filter(has);
    return [this.commands, ...near]
      .flat()
      .find((other) => other.id !== command.id && keysOf(other).some((key) => keys.includes(key)));
  }
}

const hasPage = (subject: Subject): subject is PageSubject => subject.page !== undefined;

/** Whether the switch at the top has a subject's page of the map or of the campaign. */
const placeOfPage = ({ of }: PageSubject): Opened => of ?? "map";

/** Commands in the order of the schema of `hotkeys.json`, each id once. */
function inOrder(commands: Command[]): Command[] {
  const first = commands.filter(
    ({ id }, at) => commands.findIndex((other) => other.id === id) === at,
  );
  return first.sort((a, b) => hotkeyIds.indexOf(a.id) - hotkeyIds.indexOf(b.id));
}
