import { tick } from "svelte";
import { errorText, on, part, tell } from "../bridge/index.ts";
import { type Shell, t } from "../controls/index.ts";
import { settings } from "../settings/index.ts";
import type { Screen, Size } from "./xterm.ts";

const core = part("terminal");
let lastKey = 0;

/** A tab of the panel: a shell, and the screen it shows on. */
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
  started(id: number, name: string, size: Size, printed: string): void {
    this.id = id;
    this.name = name;
    const now = this.screen?.size ?? size;
    if (now.columns !== size.columns || now.rows !== size.rows) this.resize(now);
    if (printed) this.screen?.write(printed);
    if (this.#typed) this.type(this.#typed);
  }
}

/**
 * The terminal (mdlsvensson, 2026-11-01): shells in tabs, which run on while the panel is hidden. A tab's shell starts once its
 * screen is there, so that it starts at the size it shows at.
 */
export class Terminals {
  tabs = $state.raw<Tab[]>([]);
  /** The tab that shows; null without any. */
  shown = $state.raw<Tab | null>(null);
  open = $state(false);
  readonly #shell: Shell;
  // What shells printed that no tab knows yet, by their numbers.
  readonly #early = new Map<number, string>();
  #map: string | undefined;
  // Whether another map was opened while the panel was hidden, whose shell is still to start.
  #late = false;

  constructor(shell: Shell) {
    this.#shell = shell;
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

  /**
   * Another map is open: where shells are in use, a new one starts there, and the others run on. A hidden panel stays hidden,
   * and the new one starts once it shows.
   */
  follow(map: string | undefined): void {
    if (map === undefined || map === this.#map) return;
    this.#map = map;
    if (this.open) this.add();
    else this.#late = this.tabs.length > 0;
  }

  toggle = (): void => {
    if (this.tabs.length === 0 || (this.#late && !this.open)) {
      this.add();
      return;
    }
    this.open = !this.open;
    void this.focus();
  };

  /** Opens a tab with a shell, by its id: the one in the settings unless another is named. */
  add(shell = settings.terminalShell ?? ""): void {
    const tab = new Tab(shell);
    this.tabs = [...this.tabs, tab];
    this.shown = tab;
    this.open = true;
    this.#late = false;
  }

  /** Puts the cursor in the shell that shows. */
  async focus(): Promise<void> {
    await tick();
    if (this.open) this.shown?.screen?.focus();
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
      const { id, name } = await core.start({ shell: tab.shell, ...size });
      if (gone()) {
        tell("terminal", "close", { id });
        return;
      }
      tab.started(id, name, size, this.#early.get(id) ?? "");
      this.#early.delete(id);
    } catch (error) {
      if (gone()) return;
      this.#shell.say(t("terminal.failed", { error: errorText(error) }), { warn: true });
      this.#remove(tab);
    }
  }

  #running(id: number): Tab | undefined {
    return this.tabs.find((tab) => tab.id === id);
  }

  #ended(id: number): void {
    this.#early.delete(id);
    const tab = this.#running(id);
    if (tab) this.#remove(tab);
  }

  #remove(tab: Tab): void {
    const at = this.tabs.indexOf(tab);
    const hadCursor = tab.screen?.focused;
    this.tabs = this.tabs.filter((each) => each !== tab);
    if (tab === this.shown) this.shown = this.tabs[at] ?? this.tabs[at - 1] ?? null;
    if (this.tabs.length === 0) this.open = false;
    if (hadCursor) void this.focus();
  }
}
