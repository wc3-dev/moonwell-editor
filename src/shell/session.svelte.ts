import {
  type CurrentMap,
  errorText,
  filesChanged,
  isRefusal,
  type MapInfo,
  type MapState,
  mapRead,
  on,
  part,
  type SaveReport,
} from "../bridge/index.ts";
import {
  allMade,
  inTurn,
  type OpenMap,
  type Shell,
  sendTyped,
  t,
  tCount,
} from "../controls/index.ts";
import { settings } from "../settings/index.ts";

/** What the user chose to do with the edits that are not saved. */
export type Choice = "save" | "discard" | "cancel";

/** What a dialog asks before the session goes on. */
export type Question =
  | {
      about: "unsaved";
      text: string;
      /** False where the map cannot be saved: it has changed on disk. */
      canSave: boolean;
      answer: (choice: Choice) => void;
    }
  | { about: "changedOnDisk"; text: string }
  /** Whether to read the map again from disk. */
  | { about: "reload" }
  /** Where the map is, when the core has no window to ask with. */
  | { about: "path" }
  /** Where the map is to be saved, when the core has none. */
  | { about: "saveAs" };

/** The open map: opening, saving, undo and redo. With the settings' questions off, it asks nothing and edits are lost. */
export class Session {
  readonly #messages = part("map");
  readonly #say: Shell["say"];
  readonly #opened: () => void;
  readonly #beforeSave: () => Promise<unknown>;
  #info = $state.raw<MapInfo | null>(null);
  #state = $state.raw<MapState | null>(null);
  // What the core told while it opened a map. It says where the map stands before it answers what it is, and the page
  // takes both at once.
  #told: MapState | null = null;

  /** Whether another map is on its way. The core has the one asked for first by then, and not the one that shows. */
  opening = $state(false);
  saving = $state(false);
  #waits = $state(false);
  question = $state.raw<Question | null>(null);
  /** Why no map could be opened, while none is; "" when one could. */
  problem = $state("");
  /**
   * What the last save wants the user to know, such as why the map's script is not up to date; empty for nothing. It is another
   * list only once a save says something else.
   */
  warnings = $state.raw<readonly string[]>([]);

  readonly map: OpenMap | null = $derived(
    this.#info && this.#state ? { info: this.#info, state: this.#state } : null,
  );

  /**
   * @param opened Called when another map is open.
   * @param beforeSave Called before the map is saved, which waits for it.
   */
  constructor(
    say: Shell["say"],
    opened: () => void = () => {},
    beforeSave: () => Promise<unknown> = async () => {},
  ) {
    this.#say = say;
    this.#opened = opened;
    this.#beforeSave = beforeSave;
    on("assets", "changed", ({ paths }) => filesChanged(paths));
    on("map", "changed", (state) => {
      if (this.opening) this.#told = state;
      else this.#state = state;
    });
    on("map", "otherGame", ({ map }) => {
      if (map) this.#readForGame(map);
      else void this.#askForGame();
    });
  }

  /** Whether a map is opened or saved. Neither can begin meanwhile: it would be done with the other map. */
  get busy(): boolean {
    return this.opening || this.saving || this.#waits;
  }

  /** Ends once the edits that wait for others are made; null when there are none. Nothing else begins meanwhile. */
  #editsLeft(): Promise<void> | null {
    const edits = allMade();
    if (!edits) return null;
    this.#waits = true;
    return edits.finally(() => {
      this.#waits = false;
    });
  }

  /** Shows the map the core has open, for a page that was loaded again. */
  async start(): Promise<void> {
    const open = await this.#messages.current();
    if (!open) return;
    this.#info = open.map;
    this.#state = open.state;
  }

  /** Opens the map the program was started with. The core names it once, so not before it can be opened. */
  async openFirst(): Promise<void> {
    const path = await this.#messages.startup();
    if (path !== null) await this.open(path);
  }

  /** Lets the user pick a map and opens it. */
  ask = async (archive: boolean): Promise<void> => {
    try {
      const path = await this.#messages.ask({ archive });
      if (path !== null) await this.open(path);
    } catch (error) {
      if (isRefusal(error, "noDialogs")) this.question = { about: "path" };
      else this.#fail(error);
    }
  };

  /**
   * Opens the map at a path, once the user has said what happens to the edits that are not saved.
   * @param discards Whether they said already that those go.
   */
  open = async (path: string, discards = false): Promise<void> => {
    if (this.busy) return;
    this.problem = "";
    try {
      const done = await this.#leaving(
        t("ask.beforeOpen"),
        true,
        (discard) => this.#messages.open({ path, discard }),
        discards,
      );
      if (done) this.#opened();
    } catch (error) {
      this.#fail(error);
    }
  };

  /**
   * Makes a map and opens it. Nothing is made before the user has said what happens to the edits of the open one that are not saved.
   * @param make Makes it. Gives its path, or null when there is none after all.
   * @throws What `make` does.
   */
  openMade = async (make: () => Promise<string | null>): Promise<void> => {
    if (this.busy) return;
    const left = await this.#settled(t("ask.beforeOpen"));
    if (left === "stay") return;
    const path = await make();
    if (path !== null) await this.open(path, left === "discard");
  };

  /** Reads the map again after it changed on disk. */
  reload = async (): Promise<void> => {
    if (this.busy) return;
    try {
      const done = await this.#leaving(t("ask.beforeReload"), false, (discard) =>
        this.#messages.reload({ discard }),
      );
      if (done) this.#say(t("notice.reloaded"));
    } catch (error) {
      this.#fail(error);
    }
  };

  /** Asks whether to read the map again, which the dialog says drops what is not saved. */
  askReload = async (): Promise<void> => {
    if (this.busy) return;
    sendTyped();
    if (settings.confirm) this.question = { about: "reload" };
    else await this.reloadAnyway();
  };

  /** Reads the map again, whatever is not saved. */
  reloadAnyway = async (): Promise<void> => {
    if (this.busy) return;
    sendTyped();
    const edits = this.#editsLeft();
    if (edits) await edits;
    try {
      await this.#enter(() => this.#messages.reload({ discard: true }));
      this.#say(t("notice.reloaded"));
    } catch (error) {
      this.#fail(error);
    }
  };

  /** Shows the open map as the core has read it again for the data of another game. */
  #readForGame({ map, state }: CurrentMap): void {
    this.#show(map);
    this.#state = state;
    this.#say(t("notice.otherGame"));
  }

  /**
   * Has the map read again for the data of another game, once the user has said what happens to the edits that are not saved. When
   * nothing can be asked now it only says so: they go when the map is read again.
   */
  async #askForGame(): Promise<void> {
    const later = () => this.#say(t("notice.otherGameLater"), { warn: true });
    if (this.busy || this.question || !settings.confirm) {
      later();
      return;
    }
    try {
      const done = await this.#leaving(t("ask.beforeOtherGame"), true, (discard) =>
        this.#messages.reload({ discard }),
      );
      if (done) this.#say(t("notice.otherGame"));
      else later();
    } catch (error) {
      this.#fail(error);
    }
  }

  /** Settles what is not saved before the window closes. False when the user chose to stay, or `#saveToLeave` does. */
  mayClose = async (): Promise<boolean> => (await this.#settled(t("ask.beforeClose"))) !== "stay";

  /** Has the user say what happens to the edits that are not saved: none are left, they are to go, or the map stays. */
  async #settled(question: string): Promise<"saved" | "discard" | "stay"> {
    sendTyped();
    await allMade();
    // The core answers behind the edits just sent, so it knows of them.
    const open = await this.#messages.current().catch(() => this.map);
    if (!open?.state.dirty) return "saved";
    if (!settings.confirm) return "discard";
    const choice = await this.#askUnsaved(question, true);
    if (choice === "save") return (await this.#saveToLeave()) ? "saved" : "stay";
    return choice === "discard" ? "discard" : "stay";
  }

  /** Saves the map. True when it did. */
  save = async (): Promise<boolean> => {
    if (this.busy) return false;
    sendTyped();
    this.saving = true;
    try {
      await allMade();
      await this.#beforeSave();
      const report = await this.#messages.save();
      // One that had nothing to write knows nothing new of the map.
      const news = report.written.length > 0 || report.note !== "";
      if (news && report.note !== this.warnings.join("\n")) {
        this.warnings = report.note.split("\n").filter(Boolean);
      }
      this.#say(savedText(report), {
        more: [...report.written, report.backup && t("notice.backup", { backup: report.backup })]
          .filter(Boolean)
          .join("\n"),
      });
      return true;
    } catch (error) {
      this.#notSaved(error);
      return false;
    } finally {
      this.saving = false;
    }
  };

  /**
   * Saves the map as another one, with its edits, and goes on with that one. The map it was stays as it is on disk.
   * @param path Where it goes; null to have the core ask the user.
   */
  saveAs = async (path: string | null = null): Promise<void> => {
    if (this.busy) return;
    sendTyped();
    this.saving = true;
    try {
      let note = "";
      await allMade();
      await this.#beforeSave();
      const done = await this.#enter(async () => {
        const saved = await this.#messages.saveAs({ path });
        note = saved?.note ?? "";
        return saved?.map ?? null;
      });
      if (!done) return;
      this.warnings = note.split("\n").filter(Boolean);
      this.#opened();
      this.#say(t("notice.savedAs", { path: this.map?.info.path ?? "" }));
    } catch (error) {
      if (isRefusal(error, "noDialogs")) this.question = { about: "saveAs" };
      else this.#notSaved(error);
    } finally {
      this.saving = false;
    }
  };

  #notSaved(error: unknown): void {
    if (isRefusal(error, "changedOnDisk")) {
      this.question = { about: "changedOnDisk", text: error.message };
    } else {
      this.#say(t("notice.notSaved", { error: errorText(error) }), { warn: true });
    }
  }

  /**
   * Saves the map before it is left. False when that failed, and when it has something new to warn of, which nobody could read
   * once the map is gone: leaving it again asks nothing, as all is saved.
   */
  async #saveToLeave(): Promise<boolean> {
    const known = this.warnings;
    return (await this.save()) && (this.warnings.length === 0 || this.warnings === known);
  }

  undo = async (): Promise<void> => {
    await this.#step(this.#messages.undo, t("notice.undone"), t("notice.nothingToUndo"));
  };

  redo = async (): Promise<void> => {
    await this.#step(this.#messages.redo, t("notice.redone"), t("notice.nothingToRedo"));
  };

  async #step(step: () => Promise<boolean>, done: string, nothing: string): Promise<void> {
    try {
      this.#say((await inTurn(() => step())) ? done : nothing);
    } catch (error) {
      this.#say(errorText(error), { warn: true });
    }
  }

  /**
   * Opens a map in place of the open one. The core refuses while that one has edits that are not saved, and then the user
   * says what happens to them, unless they did already. False when they chose to stay, or `#saveToLeave` does.
   */
  async #leaving(
    question: string,
    canSave: boolean,
    open: (discard: boolean) => Promise<MapInfo>,
    discards = false,
  ): Promise<boolean> {
    sendTyped();
    const edits = this.#editsLeft();
    if (edits) await edits;
    let discard = discards || !settings.confirm;
    while (!(await this.#enter(() => open(discard)))) {
      const choice = await this.#askUnsaved(question, canSave);
      if (choice === "cancel" || (choice === "save" && !(await this.#saveToLeave()))) return false;
      discard = choice === "discard";
    }
    return true;
  }

  // False when the core refused because of the edits that are not saved, and when it gave no map.
  async #enter(open: () => Promise<MapInfo | null>): Promise<boolean> {
    this.opening = true;
    try {
      const info = await open();
      if (!info) return false;
      this.#show(info);
      return true;
    } catch (error) {
      if (isRefusal(error, "unsaved")) return false;
      throw error;
    } finally {
      this.opening = false;
      this.#state = this.#told ?? this.#state;
      this.#told = null;
    }
  }

  #show(info: MapInfo): void {
    this.#info = info;
    mapRead();
    this.warnings = [];
  }

  #askUnsaved(text: string, canSave: boolean): Promise<Choice> {
    // What asked before this waits no longer.
    if (this.question?.about === "unsaved") this.question.answer("cancel");
    return new Promise((resolve) => {
      this.question = {
        about: "unsaved",
        text,
        canSave,
        answer: (choice) => {
          this.question = null;
          resolve(choice);
        },
      };
    });
  }

  #fail(error: unknown): void {
    if (this.#info) this.#say(errorText(error), { warn: true });
    else this.problem = errorText(error);
  }
}

/** What a save did, in one line: how many files, and the last two parts of where their backup is. */
function savedText(report: SaveReport): string {
  if (report.written.length === 0) return t("notice.nothingToSave");
  const backup = report.backup
    .split(/[\\/]/)
    .filter((part) => part !== "")
    .slice(-2);
  return [
    tCount("notice.saved", report.written.length),
    backup.length > 0 ? t("notice.backupIn", { folder: backup.join("\\") }) : "",
  ]
    .filter((text) => text !== "")
    .join(" · ");
}
