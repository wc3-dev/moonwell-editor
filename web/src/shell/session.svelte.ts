import {
  type CurrentMap,
  errorText,
  filesChanged,
  inSystemDialog,
  isRefusal,
  type MapInfo,
  type MapKind,
  type MapState,
  mapClosed,
  mapRead,
  mapShown,
  noSystemDialog,
  on,
  part,
  type SaveReport,
  systemDialogOpen,
} from "../bridge/index.ts";
import {
  allMade,
  inTurn,
  type Opened,
  type OpenMap,
  type Shell,
  sendTyped,
  t,
  tCount,
} from "../controls/index.ts";
import { settings } from "../settings/index.ts";
import { isCampaign, isInCampaign } from "./names.ts";
import { isSamePath } from "./recent.svelte.ts";

/** What the user chose to do with the edits that are not saved. */
export type Choice = "save" | "discard" | "cancel";

/** What a dialog asks before the session goes on. */
export type Question =
  | {
      about: "unsaved";
      text: string;
      /** False where the map cannot be saved: it has changed on disk. */
      canSave: boolean;
      /** True where the edits stay unsaved when they are not saved now, as nothing takes the map's place. */
      keeps: boolean;
      answer: (choice: Choice) => void;
    }
  | { about: "changedOnDisk"; text: string }
  /** Whether to read the map again from disk. */
  | { about: "reload" }
  /** Where the map is, when the core has no window to ask with. */
  | { about: "path" }
  /** Where the map is to be saved, when the core has none. */
  | { about: "saveAs" }
  /** Where a new campaign goes, when the core has none. */
  | { about: "newCampaign" };

/** What the shell does as another map comes. */
type Hooks = {
  /** The user is about to be shown another one of the two that are open, or another map. */
  leaves?: () => void;
  /** Another map is open, or the open one was saved as another: to the user that is the same one still. */
  opened?: (another: boolean) => void;
  /** The map, or the campaign, was closed. */
  closed?: (of: Opened) => void;
  /** The map is to be saved, which waits for this. */
  beforeSave?: () => Promise<unknown>;
};

const none: readonly string[] = [];

/**
 * The open map, and the campaign that can be open beside it: opening, saving, undo and redo. The user is at one of the two (`at`), which
 * is what every page and command goes by (`map`); the other one stays as it is, with what is not saved of it. With the settings'
 * questions off, it asks nothing and edits are lost.
 */
export class Session {
  readonly #messages = part("map");
  readonly #say: Shell["say"];
  readonly #hooks: Hooks;
  #docs = $state.raw<Partial<Record<Opened, OpenMap>>>({});
  // What the last save of each warned of.
  #warned = $state.raw<Partial<Record<Opened, readonly string[]>>>({});
  // Which of them the core has in front: all it is asked is about that one. The user can be where nothing is open meanwhile.
  #front: Opened | null = null;
  #lastId = 0;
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
  /** Whether the user is at the map or at the campaign, be one open or not. */
  at = $state.raw<Opened>("map");

  /** The one that the user is at; null while there is none. */
  readonly map: OpenMap | null = $derived(this.#docs[this.at] ?? null);

  constructor(say: Shell["say"], hooks: Hooks = {}) {
    this.#say = say;
    this.#hooks = hooks;
    on("assets", "changed", ({ paths }) => filesChanged(paths));
    on("map", "changed", (state) => {
      if (this.opening) this.#told = state;
      else this.#change(state);
    });
    on("map", "otherGame", ({ map }) => {
      if (map) this.#readForGame(map);
      else void this.#askForGame();
    });
  }

  /** The map or the campaign, whether the user is at it or not; undefined for none. */
  opened(of: Opened): OpenMap | undefined {
    return this.#docs[of];
  }

  /**
   * What the last save wants the user to know, such as why the map's script is not up to date; empty for nothing. It is another
   * list only once a save says something else.
   */
  get warnings(): readonly string[] {
    return this.#warned[this.at] ?? none;
  }

  #warn(note: string): void {
    this.#warned = { ...this.#warned, [this.at]: note.split("\n").filter(Boolean) };
  }

  /** The one in front stands otherwise now. */
  #change(state: MapState): void {
    const doc = this.#front && this.#docs[this.#front];
    if (this.#front && doc) this.#docs = { ...this.#docs, [this.#front]: { ...doc, state } };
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
    if (open.beside) this.#show(open.beside.map, open.beside.state, true);
    this.#show(open.map, open.state, true);
  }

  /**
   * Brings the user to the open map or to the open campaign, or to where one would be. What is not saved of the other one stays as it is.
   * False when they cannot go there now.
   */
  turn = async (of: Opened): Promise<boolean> => {
    if (of === this.at) return true;
    // A save that runs is of the one that they leave.
    if (this.#saves) await this.#saves;
    if (this.busy) return false;
    const doc = this.#docs[of];
    if (!doc || of === this.#front) {
      this.#hooks.leaves?.();
      this.at = of;
      return true;
    }
    try {
      return await this.#underway(
        () => this.#messages.show({ campaign: of === "campaign" }),
        ({ readAgain, note }, told) => {
          if (readAgain) this.#show(readAgain.map, readAgain.state);
          else {
            this.#docs = { ...this.#docs, [of]: { ...doc, state: told ?? doc.state } };
            this.#front = of;
            this.at = of;
            mapShown(doc.id);
          }
          if (note) this.#say(note, { warn: true });
          return true;
        },
      );
    } catch (error) {
      this.#fail(error);
      return false;
    }
  };

  /** Closes the one that the user is at, once they have said what happens to its edits that are not saved. */
  close = async (): Promise<void> => {
    if (this.busy || !this.map) return;
    const { at, map } = this;
    const left = await this.#settled(t("ask.beforeCloseMap"), at);
    if (left === "stay") return;
    try {
      await this.#underway(
        () => this.#messages.close({ discard: left === "discard" }),
        () => {
          this.#docs = { ...this.#docs, [at]: undefined };
          this.#front = null;
          mapClosed(map.id);
          return true;
        },
      );
      this.#hooks.closed?.(at);
    } catch (error) {
      this.#fail(error);
    }
  };

  /** Opens the map the program was started with. The core names it once, so not before it can be opened. */
  async openFirst(): Promise<void> {
    const path = await this.#messages.startup();
    if (path === null) return;
    await noSystemDialog();
    await this.open(path);
  }

  /** Lets the user pick a map or a campaign and opens it. */
  ask = async (kind: MapKind): Promise<void> => {
    if (this.busy) return;
    try {
      const path = await inSystemDialog(() => this.#messages.ask({ kind }));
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
   * Opens the map at a path in place of the open one, or the campaign there in place of the open campaign, once the user has said what
   * happens to its edits that are not saved. The one that is open beside the other already only comes to the front.
   * @param discards Whether they said already that those go.
   */
  open = async (path: string, discards = false): Promise<void> => {
    if (this.busy) return;
    this.problem = "";
    const of = isCampaign(path) ? "campaign" : "map";
    const there = this.#docs[of];
    if (there && of !== this.at && isSamePath(there.info.path, path)) {
      await this.turn(of);
      return;
    }
    if (settings.confirm) {
      if (this.#lacksIn(path) && !(await this.#isSavedFor())) return;
      // The core would refuse, and what is asked then is about the one that shows, as is a save.
      if (of !== this.at && there?.state.dirty && !discards && !(await this.turn(of))) return;
    }
    try {
      const done = await this.#leaving(
        t("ask.beforeOpen"),
        true,
        (discard) => this.#messages.open({ path, discard }),
        { discards, another: true },
      );
      if (done) this.#hooks.opened?.(true);
    } catch (error) {
      this.#fail(error);
    }
  };

  /** Whether a path is that of one of the open campaign's maps, and that campaign has edits that the map would come without. */
  #lacksIn(path: string): boolean {
    const { campaign } = this.#docs;
    if (!campaign?.state.dirty || !isInCampaign(path, campaign.info.path)) return false;
    // Its buttons and settings are nothing to a map; its objects and files are, and so is a map that was only just put in.
    return Object.entries(campaign.state.parts).some(
      ([part, { changes }]) => part !== "campaign" && changes > 0,
    );
  }

  /** Has the user save the campaign before one of its maps opens, which is read from disk. They can do without. False when they stay. */
  async #isSavedFor(): Promise<boolean> {
    if (!(await this.turn("campaign"))) return false;
    const choice = await this.#askUnsaved(t("ask.beforeOpenInside"), true, true);
    return choice === "discard" || (choice === "save" && (await this.#letsGo(this.save())));
  }

  /**
   * Makes a map or a campaign and opens it. Nothing is made before the user has said what happens to the edits of the open one that are
   * not saved.
   * @param make Makes it. Gives its path, or null when there is none after all.
   * @throws What `make` does.
   */
  openMade = async (make: () => Promise<string | null>, of: Opened = "map"): Promise<void> => {
    if (this.busy) return;
    const left = await this.#settled(t("ask.beforeOpen"), of);
    if (left === "stay") return;
    const path = await make();
    if (path !== null) await this.open(path, left === "discard");
  };

  /**
   * Makes a campaign and opens it.
   * @param path Where it goes; null to have the core ask the user.
   */
  newCampaign = async (path: string | null = null): Promise<void> => {
    const make = () => part("newMap").campaign({ path });
    try {
      await this.openMade(() => (path === null ? inSystemDialog(make) : make()), "campaign");
    } catch (error) {
      if (isRefusal(error, "noDialogs")) this.#put({ about: "newCampaign" });
      else this.#fail(error);
    }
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
    this.#show(map, state);
    this.#say(t("notice.otherGame"));
  }

  /**
   * Has the map read again for the data of another game, once the user has said what happens to the edits that are not saved. When
   * nothing can be asked now it only says so: they go when the map is read again.
   */
  async #askForGame(): Promise<void> {
    const later = () => this.#say(t("notice.otherGameLater"), { warn: true });
    if (this.busy || this.question || !settings.confirm || this.at !== this.#front) {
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
  mayClose = async (): Promise<boolean> => {
    const beside = this.at === "map" ? "campaign" : "map";
    for (const of of [this.at, beside] as const) {
      if ((await this.#settled(t("ask.beforeClose"), of)) === "stay") return false;
    }
    return true;
  };

  /**
   * Has the user say what happens to the edits of the map or the campaign that are not saved: none are left, they are to go, or it
   * stays. They are shown what they are asked about.
   */
  async #settled(question: string, of: Opened): Promise<"saved" | "discard" | "stay"> {
    // What a save that runs has on its way to the disk is neither to be lost nor to be asked about. An opening is not waited for: it
    // may wait for the user itself.
    if (this.#saves && !(await this.#letsGo(this.#saves))) return "stay";
    if (of !== this.at) {
      // Nothing is on its way to that one.
      if (!this.#docs[of]?.state.dirty) return "saved";
      if (!settings.confirm) return "discard";
      if (!(await this.turn(of))) return "stay";
    }
    // None is open where the user is, such as on the Campaign page. The core has the other in front, and would speak of that one, and
    // save it.
    if (!this.#docs[of] && this.#front && this.#front !== of) return "saved";
    for (;;) {
      sendTyped();
      await allMade();
      if (!(await this.#isEdited())) return "saved";
      if (!settings.confirm) return "discard";
      const choice = await this.#askUnsaved(question, true);
      if (choice === "discard") return "discard";
      // What was edited while it was saved is asked about in its turn.
      if (choice === "cancel" || !(await this.#letsGo(this.save()))) return "stay";
    }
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
      await this.#hooks.beforeSave?.();
      const report = await this.#messages.save();
      // One that had nothing to do knows nothing new of the map.
      const news = report.written.length + report.removed.length > 0 || report.note !== "";
      if (news && report.note !== this.warnings.join("\n")) {
        this.#warn(report.note);
      }
      this.#say(savedText(report), {
        more: [
          ...report.written,
          ...report.removed.map((file) => t("notice.tookOutFile", { file })),
        ].join("\n"),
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
      await this.#hooks.beforeSave?.();
      const done = await this.#enter(async () => {
        const saved = await (path === null ? inSystemDialog(saveAs) : saveAs());
        note = saved?.note ?? "";
        return saved?.map ?? null;
      });
      if (!done) return true;
      this.#warn(note);
      this.#hooks.opened?.(false);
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
    try {
      return await this.#underway(open, (info, told) => {
        if (info) this.#show(info, told, another);
        return info !== null;
      });
    } catch (error) {
      if (isRefusal(error, "unsaved")) return false;
      throw error;
    }
  }

  /**
   * Asks the core to have something else in front. The page takes nothing for a map meanwhile.
   * @param take Shows what it is by its answer, and where the core has told that it stands. False when all is as it was.
   */
  async #underway<Answer>(
    ask: () => Promise<Answer>,
    take: (answer: Answer, told: MapState | null) => boolean,
  ): Promise<boolean> {
    // For the map that is open still: what is typed, and the edits that wait for others.
    for (sendTyped(); allMade(); sendTyped()) await this.#editsLeft();
    this.#hooks.leaves?.();
    this.opening = true;
    let taken = false;
    try {
      const answer = await ask();
      taken = take(answer, this.#told);
      return taken;
    } finally {
      this.opening = false;
      // It is of the one before then, which the core has still.
      if (!taken && this.#told) this.#change(this.#told);
      this.#told = null;
    }
  }

  /**
   * Shows the map or the campaign that the core has in front.
   * @param state Where it stands; null for what is known of it.
   * @param another Whether it is another one to the user, and not the open one read again or saved as another.
   */
  #show(info: MapInfo, state: MapState | null, another = false): void {
    const of = info.isCampaign ? "campaign" : "map";
    const before = this.#docs[of];
    const now = state ?? before?.state;
    if (!now) throw new Error("The core has not told where the map stands.");
    const id = before && !another ? before.id : ++this.#lastId;
    if (before && before.id !== id) mapClosed(before.id);
    this.#docs = { ...this.#docs, [of]: { id, info, state: now } };
    this.#warned = { ...this.#warned, [of]: none };
    this.#front = of;
    this.at = of;
    mapRead(id);
  }

  /** Asks something. What was asked before it waits no longer, as if the user had cancelled that. */
  #put(question: Question): void {
    if (this.question?.about === "unsaved") this.question.answer("cancel");
    this.question = question;
  }

  #askUnsaved(text: string, canSave: boolean, keeps = false): Promise<Choice> {
    return new Promise((resolve) => {
      this.#put({
        about: "unsaved",
        text,
        canSave,
        keeps,
        answer: (choice) => {
          this.question = null;
          resolve(choice);
        },
      });
    });
  }

  #fail(error: unknown): void {
    if (this.map) this.#say(errorText(error), { warn: true });
    else this.problem = errorText(error);
  }
}

/** What a save did, in one line: how many files it wrote and took out. */
function savedText(report: SaveReport): string {
  const [written, removed] = [report.written.length, report.removed.length];
  if (written + removed === 0) return t("notice.nothingToSave");
  if (written === 0) return tCount("notice.tookOut", removed);
  return (
    tCount("notice.saved", written) +
    (removed > 0 ? t("notice.tookOutToo", { count: removed }) : "")
  );
}
