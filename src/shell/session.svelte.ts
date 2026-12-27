import {
  type CurrentMap,
  errorText,
  filesChanged,
  inSystemDialog,
  isRefusal,
  type MapInfo,
  type MapState,
  mapRead,
  on,
  part,
  type SaveReport,
  systemDialogOpen,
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
  readonly #opened: (another: boolean) => void;
  readonly #beforeSave: () => Promise<unknown>;
  #info = $state.raw<MapInfo | null>(null);
  #state = $state.raw<MapState | null>(null);
  #id = $state(0);
  // The save that runs, with what comes right after it: false when one failed. Null while none runs.
  #saves: Promise<boolean> | null = null;
  // Whether one more save was asked for while one runs.
  #again = false;
  // What the core told while it opened a map. It says where the map stands before it answers what it is, and the page
  // takes both at once.
  #told: MapState | null = null;

  /**
   * Whether another map is on its way. The core has the one asked for first by then, and not the one that shows: what the user did
   * to that one would be done to the other. So the page takes nothing for the map meanwhile.
   */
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
    this.#info && this.#state ? { id: this.#id, info: this.#info, state: this.#state } : null,
  );

  /**
   * @param opened Called when another map is open, and when the open one was saved as another: to the user that is the same one still.
   * @param beforeSave Called before the map is saved, which waits for it.
   */
  constructor(
    say: Shell["say"],
    opened: (another: boolean) => void = () => {},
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

  /**
   * Whether a map is opened or saved, or the user is asked with a dialog of the system's. Nothing else of that kind can begin
   * meanwhile: it would be done with the other map, or behind the dialog.
   */
  get busy(): boolean {
    return this.opening || this.saving || this.#waits || systemDialogOpen();
  }

  /** Ends once the edits that wait for others are made. Nothing else begins meanwhile. */
  #editsLeft(): Promise<void> | undefined {
    this.#waits = true;
    return allMade()?.finally(() => {
      this.#waits = false;
    });
  }

  /** Shows the map the core has open, for a page that was loaded again. */
  async start(): Promise<void> {
    const open = await this.#messages.current();
    if (!open) return;
    this.#id++;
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
    if (this.busy) return;
    try {
      const path = await inSystemDialog(() => this.#messages.ask({ archive }));
      if (path === null) return;
      // One that was asked for before the dialog was there. The core had it wait for that.
      await this.#saves;
      await this.open(path);
    } catch (error) {
      if (isRefusal(error, "noDialogs")) this.#put({ about: "path" });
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
        { discards, another: true },
      );
      if (done) this.#opened(true);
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
    if (settings.confirm) this.#put({ about: "reload" });
    else await this.reloadAnyway();
  };

  /** Reads the map again, whatever is not saved. */
  reloadAnyway = async (): Promise<void> => {
    if (this.busy) return;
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

  /** Settles what is not saved before the window closes. False when the user chose to stay, or `#letsGo` does. */
  mayClose = async (): Promise<boolean> => (await this.#settled(t("ask.beforeClose"))) !== "stay";

  /** Has the user say what happens to the edits that are not saved: none are left, they are to go, or the map stays. */
  async #settled(question: string): Promise<"saved" | "discard" | "stay"> {
    // What a save that runs has on its way to the disk is neither to be lost nor to be asked about. An opening is not waited for: it
    // may wait for the user itself.
    if (this.#saves && !(await this.#letsGo(this.#saves))) return "stay";
    sendTyped();
    await allMade();
    if (!(await this.#isEdited())) return "saved";
    if (!settings.confirm) return "discard";
    const choice = await this.#askUnsaved(question, true);
    if (choice === "save") return (await this.#letsGo(this.save())) ? "saved" : "stay";
    return choice === "discard" ? "discard" : "stay";
  }

  /** Whether the map has edits that are not saved. The core answers behind those just sent, so it knows of them. */
  async #isEdited(): Promise<boolean> {
    const open = await this.#messages.current().catch(() => this.map);
    return open?.state.dirty === true;
  }

  /**
   * Saves the map. True when it did. While a save runs already it is false at once, and that one is followed by another for what was
   * edited since.
   */
  save = async (): Promise<boolean> => {
    // There is nothing to save of a map that is on its way, or will be once the last edits of this one are made.
    if (this.opening || this.#waits) return false;
    if (this.saving) {
      sendTyped();
      this.#again = true;
      return false;
    }
    return this.#runSave(this.#saveNow);
  };

  /** Runs a save, which gives false when it failed, and another when one was asked for meanwhile and finds something edited. */
  #runSave(first: () => Promise<boolean>): Promise<boolean> {
    this.#again = false;
    const all = async () => {
      try {
        let done = await first();
        while (done && this.#again) {
          this.#again = false;
          if (await this.#isEdited()) done = await this.#saveNow();
        }
        return done;
      } finally {
        this.saving = false;
        this.#saves = null;
      }
    };
    this.saving = true;
    const saves = all();
    this.#saves = saves;
    return saves;
  }

  readonly #saveNow = async (): Promise<boolean> => {
    sendTyped();
    try {
      await allMade();
      await this.#beforeSave();
      const report = await this.#messages.save();
      // One that had nothing to do knows nothing new of the map.
      const news = report.written.length + report.removed.length > 0 || report.note !== "";
      if (news && report.note !== this.warnings.join("\n")) {
        this.warnings = report.note.split("\n").filter(Boolean);
      }
      this.#say(savedText(report), {
        more: [
          ...report.written,
          ...report.removed.map((file) => t("notice.tookOutFile", { file })),
          report.backup && t("notice.backup", { backup: report.backup }),
        ]
          .filter(Boolean)
          .join("\n"),
      });
      return true;
    } catch (error) {
      this.#notSaved(error);
      return false;
    }
  };

  /**
   * Saves the map as another one, with its edits, and goes on with that one. The map it was stays as it is on disk.
   * @param path Where it goes; null to have the core ask the user.
   */
  saveAs = async (path: string | null = null): Promise<void> => {
    if (!this.busy) await this.#runSave(() => this.#saveAsNow(path));
  };

  /** False when that failed, and not when the user gave no place. */
  async #saveAsNow(path: string | null): Promise<boolean> {
    sendTyped();
    const saveAs = () => this.#messages.saveAs({ path });
    try {
      let note = "";
      await allMade();
      await this.#beforeSave();
      const done = await this.#enter(async () => {
        const saved = await (path === null ? inSystemDialog(saveAs) : saveAs());
        note = saved?.note ?? "";
        return saved?.map ?? null;
      });
      if (!done) return true;
      this.warnings = note.split("\n").filter(Boolean);
      this.#opened(false);
      this.#say(t("notice.savedAs", { path: this.map?.info.path ?? "" }));
      return true;
    } catch (error) {
      if (isRefusal(error, "noDialogs")) {
        this.#put({ about: "saveAs" });
        return true;
      }
      this.#notSaved(error);
      return false;
    }
  }

  #notSaved(error: unknown): void {
    if (isRefusal(error, "changedOnDisk")) {
      this.#put({ about: "changedOnDisk", text: error.message });
    } else {
      this.#say(t("notice.notSaved", { error: errorText(error) }), { warn: true });
    }
  }

  /**
   * Whether a save lets the map be left. It does not when it failed, nor when it has something new to warn of, which nobody could read
   * once the map is gone: leaving it again asks nothing, as all is saved.
   */
  async #letsGo(saving: Promise<boolean>): Promise<boolean> {
    const known = this.warnings;
    return (await saving) && (this.warnings.length === 0 || this.warnings === known);
  }

  undo = async (): Promise<void> => {
    await this.#step(this.#messages.undo, t("notice.undone"), t("notice.nothingToUndo"));
  };

  redo = async (): Promise<void> => {
    await this.#step(this.#messages.redo, t("notice.redone"), t("notice.nothingToRedo"));
  };

  async #step(step: () => Promise<boolean>, done: string, nothing: string): Promise<void> {
    // What a number's arrow or a brush has done and not sent is the last edit.
    sendTyped();
    try {
      this.#say((await inTurn(() => step())) ? done : nothing);
    } catch (error) {
      this.#say(errorText(error), { warn: true });
    }
  }

  /**
   * Opens a map in place of the open one. The core refuses while that one has edits that are not saved, and then the user
   * says what happens to them, unless they did already. False when they chose to stay, or `#letsGo` does.
   */
  async #leaving(
    question: string,
    canSave: boolean,
    open: (discard: boolean) => Promise<MapInfo>,
    { discards = false, another = false } = {},
  ): Promise<boolean> {
    let discard = discards || !settings.confirm;
    while (!(await this.#enter(() => open(discard), another))) {
      const choice = await this.#askUnsaved(question, canSave);
      if (choice === "cancel" || (choice === "save" && !(await this.#letsGo(this.save()))))
        return false;
      discard = choice === "discard";
    }
    return true;
  }

  // False when the core refused because of the edits that are not saved, and when it gave no map.
  async #enter(open: () => Promise<MapInfo | null>, another = false): Promise<boolean> {
    // For the map that is open still: what is typed, and the edits that wait for others.
    for (sendTyped(); allMade(); sendTyped()) await this.#editsLeft();
    this.opening = true;
    try {
      const info = await open();
      if (!info) return false;
      this.#show(info, another);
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

  /** @param another Whether it is another map to the user, and not the open one read again or saved as another. */
  #show(info: MapInfo, another = false): void {
    if (another) this.#id++;
    this.#info = info;
    mapRead();
    this.warnings = [];
  }

  /** Asks something. What was asked before it waits no longer, as if the user had cancelled that. */
  #put(question: Question): void {
    if (this.question?.about === "unsaved") this.question.answer("cancel");
    this.question = question;
  }

  #askUnsaved(text: string, canSave: boolean): Promise<Choice> {
    return new Promise((resolve) => {
      this.#put({
        about: "unsaved",
        text,
        canSave,
        answer: (choice) => {
          this.question = null;
          resolve(choice);
        },
      });
    });
  }

  #fail(error: unknown): void {
    if (this.#info) this.#say(errorText(error), { warn: true });
    else this.problem = errorText(error);
  }
}

/** What a save did, in one line: how many files it wrote and took out, and the last two parts of where their backup is. */
function savedText(report: SaveReport): string {
  const [written, removed] = [report.written.length, report.removed.length];
  if (written + removed === 0) return t("notice.nothingToSave");
  const backup = report.backup
    .split(/[\\/]/)
    .filter((part) => part !== "")
    .slice(-2);
  return [
    written === 0
      ? tCount("notice.tookOut", removed)
      : tCount("notice.saved", written) +
        (removed > 0 ? t("notice.tookOutToo", { count: removed }) : ""),
    backup.length > 0 ? t("notice.backupIn", { folder: backup.join("\\") }) : "",
  ]
    .filter((text) => text !== "")
    .join(" · ");
}
