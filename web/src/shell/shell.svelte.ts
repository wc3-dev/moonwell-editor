import { errorText, onLost } from "../bridge/index.ts";
import type { Command, Notice, Shell, Subject } from "../controls/index.ts";
import { t } from "../controls/index.ts";
import { GameData } from "./gameData.svelte.ts";
import { Session } from "./session.svelte.ts";

/**
 * Everything around the subjects' pages: the open map, the game's data, the commands and their keys, and the messages in
 * the status bar. The subjects plug into it (`Subject`), and it knows none of them by name.
 */
export class EditorShell implements Shell {
  readonly game = new GameData();
  readonly session: Session;
  readonly subjects: Subject[];
  /** The subject whose page shows. */
  current = $state.raw<Subject | undefined>();
  notice = $state.raw<({ text: string } & Notice) | null>(null);
  /** Why the page cannot talk to the core; "" when it can. */
  problem = $state("");
  readonly commands: Command[];
  // The map the program was started with comes before any the user picks.
  #started = $state(false);
  #timer: ReturnType<typeof setTimeout> | undefined;

  /** @param subjects Makes the subjects, which are handed the shell. */
  constructor(subjects: (shell: Shell) => Subject[]) {
    this.session = new Session(this.say);
    const { session } = this;
    const mapOpen = () => session.map !== null;
    const canOpen = () => this.#started && this.game.view === "ready" && !session.opening;
    this.commands = [
      {
        id: "openFolder",
        name: t("command.openFolder"),
        keys: [],
        ready: canOpen,
        run: () => session.ask(false),
      },
      {
        id: "openArchive",
        name: t("command.openArchive"),
        keys: [],
        ready: canOpen,
        run: () => session.ask(true),
      },
      {
        id: "save",
        name: t("command.save"),
        keys: ["Ctrl+S"],
        ready: mapOpen,
        run: session.save,
      },
      {
        id: "undo",
        name: t("command.undo"),
        keys: ["Ctrl+Z"],
        ready: mapOpen,
        boxHasIt: true,
        run: session.undo,
      },
      {
        id: "redo",
        name: t("command.redo"),
        keys: ["Ctrl+Y", "Ctrl+Shift+Z"],
        ready: mapOpen,
        boxHasIt: true,
        run: session.redo,
      },
    ];
    this.subjects = subjects(this);
    this.current = this.subjects[0];
    onLost(() => {
      this.problem = t("error.lost");
    });
  }

  get map() {
    return this.session.map;
  }

  /** Asks the core where things stand, and opens the map the program was started with. */
  async start(): Promise<void> {
    try {
      await this.game.start();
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

  /** A command of the shell by its id. */
  command(id: string): Command {
    const found = this.commands.find((command) => command.id === id);
    if (!found) throw new Error(`The shell has no command ${id}.`);
    return found;
  }

  /** The command a key stands for: of the subject whose page shows, else of the shell. */
  commandOf(key: string): Command | undefined {
    const ofPage = this.map ? (this.current?.commands ?? []) : [];
    return [...ofPage, ...this.commands].find((command) => command.keys.includes(key));
  }
}
