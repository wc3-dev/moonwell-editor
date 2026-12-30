import { tick } from "svelte";
import { errorText, on, part, type TerminalStarted, tell } from "../bridge/index.ts";
import { type Shell, t } from "../controls/index.ts";
import { settings } from "../settings/index.ts";
import { Play } from "./play.svelte.ts";
import type { Screen, Size } from "./xterm.ts";

const core = part("terminal");
let lastKey = 0;

/** A tab of the console with a shell, and the screen it shows on. */
export class Tab {
  readonly key = String(++lastKey);
  /** The shell's name; "" until it has started. */
  name = $state("");
  /** The core's number for the shell; null until it has started. */
  id: number | null = null;
  /** Null until it is there. */
  screen = $state.raw<Screen | null>(null);
  // What was typed before the shell had started.
  #typed = "";

  /** @param shell The shell to run, by its id; "" for the first one found. */
  constructor(readonly shell: string) {}

  type = (text: string): void => {
    if (this.id === null) this.#typed += text;
    else tell("terminal", "write", { id: this.id, text });
  };

  resize = (size: Size): void => {
    if (this.id !== null) tell("terminal", "resize", { id: this.id, ...size });
  };

  /** Its shell runs now. It started at a size, and has printed something already. */
  started({ id, name, windowsBuild }: TerminalStarted, size: Size, printed: string): void {
    this.id = id;
    this.name = name;
    this.screen?.runsOn(windowsBuild);
    const now = this.screen?.size ?? size;
    if (now.columns !== size.columns || now.rows !== size.rows) this.resize(now);
    if (printed) this.screen?.write(printed);
    if (this.#typed) this.type(this.#typed);
  }
}

/** What shows: a shell, what is wrong with the map, or what came of playing it. */
export type Shown = Tab | "problems" | "game";

/**
 * The console: a tab with what is wrong with the map, one with what came of playing it, and the terminal (mdlsvensson, 2026-11-01), whose shells have a tab each
 * and run on while the console is hidden. A tab's shell starts once its screen is there, so that it starts at the size it shows
 * at.
 */
export class Terminals {
  /** Those with a shell. */
  tabs = $state.raw<Tab[]>([]);
  /** The tab that shows. */
  shown = $state.raw<Shown>("problems");
  open = $state(false);
  /** Playing the map. */
  readonly play: Play;
  readonly #shell: Shell;
  /** The shell that showed last, which the terminal's key goes back to. */
  #last: Tab | null = null;
  // What shells printed that no tab knows yet, by their numbers.
  readonly #early = new Map<number, string>();
  // How many shells are being started, and which ended before the core's answer told whose they are.
  #starting = 0;
  readonly #over = new Set<number>();
  #map: string | undefined;
  // Whether another map was opened while the panel was hidden, whose shell is still to start.
  #late = false;

  /** The shells of the computer. None when the core cannot say, which is said why. */
  async shells(): Promise<Awaited<ReturnType<typeof core.shells>>> {
    try {
      return await core.shells();
    } catch (error) {
      this.#shell.say(errorText(error), { warn: true });
      return [];
    }
  }

  constructor(shell: Shell) {
    this.#shell = shell;
    this.play = new Play(shell);
    on("terminal", "output", ({ id, text }) => {
      const tab = this.#running(id);
      if (tab) tab.screen?.write(text);
      else this.#early.set(id, (this.#early.get(id) ?? "") + text);
    });
    on("terminal", "exit", ({ id }) => this.#ended(id));
    // Those of the page before this one have no tab here. When the core cannot be asked, the window says so.
    core.closeAll().catch(() => {});
  }

  /** The path of the open map; undefined for none. */
  get map(): string | undefined {
    return this.#shell.map?.info.path;
  }

  get problems(): readonly string[] {
    return this.#shell.problems;
  }

  get warnings(): readonly string[] {
    return this.#shell.warnings;
  }

  get #showsShell(): boolean {
    return this.open && this.shown instanceof Tab;
  }

  /**
   * Another map is open: where shells are in use, a new one starts there, and the others run on. While no shell shows, the new
   * one starts once one is to show, unless the user goes to one of the others before that.
   */
  follow(map: string | undefined): void {
    if (map === undefined || map === this.#map) return;
    this.#map = map;
    if (this.#showsShell) this.add();
    else this.#late = this.tabs.length > 0;
  }

  /** Shows a shell, or hides the console when one shows. */
  toggle = (): void => {
    const shell = this.#last ?? this.tabs[0];
    if (this.#showsShell) this.open = false;
    else if (!shell || this.#late) this.add();
    else this.show(shell);
  };

  /** Shows the console as it was left, or hides it. */
  toggleOpen = (): void => {
    if (this.open || !(this.shown instanceof Tab)) this.open = !this.open;
    else this.toggle();
  };

  /** Goes to a tab, and leaves the cursor where it is. */
  goTo(tab: Shown): void {
    this.shown = tab;
    if (!(tab instanceof Tab)) return;
    this.#last = tab;
    this.#late = false;
  }

  /** Shows a tab, with the cursor in its shell when it has one. */
  show = (tab: Shown): void => {
    this.goTo(tab);
    this.open = true;
    void this.focus();
  };

  /** Opens a tab with a shell, by its id: the one in the settings unless another is named. */
  add(shell = settings.terminalShell ?? ""): void {
    const tab = new Tab(shell);
    this.tabs = [...this.tabs, tab];
    this.show(tab);
  }

  /** Puts the cursor in the shell that shows. */
  async focus(): Promise<void> {
    await tick();
    if (this.open && this.shown instanceof Tab) this.shown.screen?.focus();
  }

  /** Closes a tab and ends its shell. */
  close(tab: Tab): void {
    if (tab.id !== null) tell("terminal", "close", { id: tab.id });
    this.#remove(tab);
    void this.focus();
  }

  /** Opens a tab's screen in an element, and starts its shell at the size that the screen has there. */
  async start(tab: Tab, element: HTMLElement): Promise<void> {
    const gone = () => !this.tabs.includes(tab);
    try {
      const { openScreen } = await import("./xterm.ts");
      const screen = await openScreen(element, { ontype: tab.type, onresize: tab.resize });
      if (gone()) {
        screen.dispose();
        return;
      }
      tab.screen = screen;
      if (tab === this.shown) void this.focus();
      const { size } = screen;
      const { started, printed, over } = await this.#startShell(tab.shell, size);
      if (gone()) {
        if (!over) tell("terminal", "close", { id: started.id });
      } else if (over) this.#remove(tab);
      else tab.started(started, size, printed);
    } catch (error) {
      if (gone()) return;
      this.#shell.say(t("terminal.failed", { error: errorText(error) }), { warn: true });
      this.#remove(tab);
    }
  }

  /** Starts a shell, and gives what is known of it by then: what it has printed, and whether it has ended. */
  async #startShell(shell: string, size: Size) {
    this.#starting++;
    try {
      const started = await core.start({ shell, ...size });
      const { id } = started;
      const printed = this.#early.get(id) ?? "";
      this.#early.delete(id);
      return { started, printed, over: this.#over.has(id) };
    } finally {
      if (--this.#starting === 0) this.#over.clear();
    }
  }

  #running(id: number): Tab | undefined {
    return this.tabs.find((tab) => tab.id === id);
  }

  #ended(id: number): void {
    this.#early.delete(id);
    const tab = this.#running(id);
    if (tab) this.#remove(tab);
    else if (this.#starting > 0) this.#over.add(id);
  }

  #remove(tab: Tab): void {
    const at = this.tabs.indexOf(tab);
    const hadCursor = tab.screen?.focused;
    this.tabs = this.tabs.filter((each) => each !== tab);
    const beside = this.tabs[at] ?? this.tabs[at - 1];
    if (tab === this.#last) this.#last = beside ?? null;
    if (tab === this.shown) {
      this.shown = beside ?? "problems";
      if (!beside) this.open = false;
    }
    if (hadCursor) void this.focus();
  }
}
