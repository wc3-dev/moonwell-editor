import { errorText, onLost } from "../bridge/index.ts";
import type {
  Command,
  Fact,
  Notice,
  Page,
  Panel,
  Place,
  Shell,
  Subject,
} from "../controls/index.ts";
import { nameWithKey, sendTyped, t } from "../controls/index.ts";
import { hotkeyIds, settings } from "../settings/index.ts";
import { Frame } from "./frame.svelte.ts";
import { GameData } from "./gameData.svelte.ts";
import { History } from "./history.svelte.ts";
import { keysOf } from "./hotkeys.ts";
import { shownKey } from "./keys.ts";
import { Session } from "./session.svelte.ts";

/** The shell's own dialogs. */
export type Shown = "settings" | "about" | "alpha" | "palette";

/**
 * Everything around the subjects' pages: the window, the open map, the game's data, the commands and their keys, and the
 * messages in the status bar. The subjects plug into it (`Subject`), and it knows none of them by name.
 */
export class EditorShell implements Shell {
  readonly game = new GameData();
  readonly history = new History();
  readonly session: Session;
  readonly frame: Frame;
  readonly subjects: Subject[];
  /** What shows under every page; null for nothing. */
  readonly panel: Panel | null;
  /** The subject whose page shows. */
  current = $state.raw<Subject | undefined>();
  /** The dialog that is open; the notice the editor opens with, until the settings turn it off. */
  dialog = $state.raw<Shown | null>(settings.alphaNotice ? "alpha" : null);
  notice = $state.raw<({ text: string } & Notice) | null>(null);
  /** Why the page cannot talk to the core; "" when it can. */
  problem = $state("");
  /** The commands that count on every page. */
  readonly commands: Command[];
  // The map the program was started with comes before any the user picks.
  #started = $state(false);
  #timer: ReturnType<typeof setTimeout> | undefined;

  /**
   * @param subjects Makes the subjects, which are handed the shell.
   * @param panel Makes what shows under every page.
   */
  constructor(subjects: (shell: Shell) => Subject[], panel?: (shell: Shell) => Panel) {
    this.session = new Session(this.say, () => this.history.clear());
    this.frame = new Frame(this.session.mayClose);
    this.subjects = subjects(this);
    this.current = this.subjects[0];
    this.panel = panel?.(this) ?? null;
    this.commands = [
      ...this.#ownCommands(),
      ...(this.panel ? [this.panel.toggle] : []),
      ...this.subjects.map(this.#showing),
    ];
    onLost(() => {
      this.problem = t("error.lost");
    });
  }

  #ownCommands(): Command[] {
    const { session, history } = this;
    const mapOpen = () => session.map !== null;
    const canOpen = () => this.canOpen;
    const shows = (dialog: Shown) => () => {
      this.dialog = dialog;
    };
    const command = (id: string, name: string, keys: string[], more: Partial<Command>) =>
      ({ id, name, keys, ...more }) as Command;
    return [
      command("save", t("command.save"), ["Ctrl+S"], { ready: mapOpen, run: session.save }),
      command("undo", t("command.undo"), ["Ctrl+Z"], {
        ready: mapOpen,
        boxHasIt: true,
        run: session.undo,
      }),
      command("redo", t("command.redo"), ["Ctrl+Y", "Ctrl+Shift+Z"], {
        ready: mapOpen,
        boxHasIt: true,
        run: session.redo,
      }),
      command("back", t("command.back"), ["Alt+ArrowLeft"], {
        ready: () => history.behind.length > 0,
        run: () => this.walk(-1),
      }),
      command("forward", t("command.forward"), ["Alt+ArrowRight"], {
        ready: () => history.ahead.length > 0,
        run: () => this.walk(1),
      }),
      command("settings", t("command.settings"), ["F10"], { run: shows("settings") }),
      command("commandPalette", t("command.commandPalette"), ["Ctrl+Shift+P"], {
        panelHasIt: true,
        run: shows("palette"),
      }),
      command("openFolder", t("command.openFolder"), [], {
        ready: canOpen,
        run: () => session.ask(false),
      }),
      command("openArchive", t("command.openArchive"), ["Ctrl+O"], {
        ready: canOpen,
        run: () => session.ask(true),
      }),
      command("reload", t("command.reload"), [], { ready: mapOpen, run: session.askReload }),
      command("about", t("command.about"), [], { run: shows("about") }),
    ];
  }

  #showing = (subject: Subject): Command => ({
    id: subject.page.id,
    name: t("command.showPage", { page: subject.page.name }),
    keys: subject.page.keys ?? [],
    ready: () => this.page !== null && this.current !== subject && !subject.page.empty?.(),
    run: () => this.#go(subject),
  });

  /** Shows a subject's page, once what is typed on the one that shows is sent: its boxes go with it. */
  #go(subject: Subject | undefined): void {
    if (subject !== this.current) sendTyped();
    this.current = subject;
  }

  get map() {
    return this.session.map;
  }

  /** The page that shows; null while no map is open, or the game's data is not there to show it with. */
  get page(): Page | null {
    const hasGame = this.game.view !== "missing" && this.game.view !== "failed";
    return (this.map && hasGame && this.current?.page) || null;
  }

  /** What of the open map is changed and not saved, as the subjects call it; "" for nothing. */
  get changed(): string {
    const { map } = this;
    const all = this.subjects.map(({ changed }) => (map && changed?.(map.state)) || "");
    return new Intl.ListFormat("en").format(all.filter(Boolean));
  }

  /** What the subjects know of the open map as a whole. */
  get facts(): Fact[] {
    return this.subjects.flatMap(({ facts }) => facts?.() ?? []);
  }

  /** Whether the user can open a map now. */
  get canOpen(): boolean {
    return this.#started && this.game.view === "ready" && !this.session.opening;
  }

  /** Asks the core where things stand, and opens the map the program was started with. */
  async start(): Promise<void> {
    try {
      await Promise.all([this.frame.start(), this.game.start()]);
      await this.session.start();
      await this.game.ready;
      if (!this.map) await this.session.openFirst();
      this.#started = true;
    } catch (error) {
      this.problem = errorText(error);
    }
  }

  say = (text: string, options: Notice = {}): void => {
    clearTimeout(this.#timer);
    this.notice = { text, ...options };
    this.#timer = setTimeout(() => (this.notice = null), (options.warn ? 10 : 6) * 1000);
  };

  visit = (place: Place): void => {
    this.history.visit({ place, subject: this.current });
  };

  show = (page: string): void => {
    this.#go(this.subjects.find((subject) => subject.page.id === page) ?? this.current);
  };

  get pick(): Shell["pick"] {
    const asked = this.subjects.find((subject) => subject.pick);
    if (!asked) return null;
    return async (what) => {
      const asking = this.current;
      this.#go(asked);
      try {
        return (await asked.pick?.(what)) ?? null;
      } finally {
        // The user may have gone to another page instead.
        if (this.current === asked) this.#go(asking);
      }
    };
  }

  get showObject(): Shell["showObject"] {
    const shows = this.subjects.find((subject) => subject.showObject);
    if (!shows) return null;
    return (kind, id) => {
      this.#go(shows);
      shows.showObject?.(kind, id);
    };
  }

  /** Goes a number of steps forward through the places the user has been to, or back when it is below 0. */
  walk = (by: number): void => {
    const visit = this.history.move(by);
    if (!visit) return;
    this.#go(visit.subject);
    void visit.place.show();
  };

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

  /** The commands that count on the page that shows: those of its subject, then the shell's. */
  get #here(): Command[] {
    return [...(this.page ? (this.current?.commands ?? []) : []), ...this.commands];
  }

  /** The command a key stands for. Of two that have it, it is the one that comes first in the schema of `hotkeys.json`. */
  commandOf(key: string): Command | undefined {
    return inOrder(this.#here).find((command) => keysOf(command).includes(key));
  }

  /** What the command palette offers: everything that can run now. */
  offers(): Command[] {
    return inOrder(this.#here).filter(
      ({ id, ready }) => id !== "commandPalette" && (ready?.() ?? true),
    );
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

/** Commands in the order of the schema of `hotkeys.json`, each id once. */
function inOrder(commands: Command[]): Command[] {
  const first = commands.filter(
    ({ id }, at) => commands.findIndex((other) => other.id === id) === at,
  );
  return first.sort((a, b) => hotkeyIds.indexOf(a.id) - hotkeyIds.indexOf(b.id));
}
