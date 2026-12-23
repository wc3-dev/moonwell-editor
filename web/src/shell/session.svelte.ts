import {
  errorText,
  isRefusal,
  type MapInfo,
  type MapState,
  on,
  part,
  type SaveReport,
} from "../bridge/index.ts";
import { type OpenMap, type Shell, sendTyped, t, tCount } from "../controls/index.ts";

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
  /** Where the map is, when the core has no window to ask with. */
  | { about: "path" };

/** The open map: opening, saving, undo and redo. */
export class Session {
  readonly #messages = part("map");
  readonly #say: Shell["say"];
  #info = $state.raw<MapInfo | null>(null);
  #state = $state.raw<MapState | null>(null);
  // What the core told while it opened a map. It says where the map stands before it answers what it is, and the page
  // takes both at once.
  #told: MapState | null = null;

  opening = $state(false);
  saving = $state(false);
  question = $state.raw<Question | null>(null);
  /** Why no map could be opened, while none is; "" when one could. */
  problem = $state("");

  readonly map: OpenMap | null = $derived(
    this.#info && this.#state ? { info: this.#info, state: this.#state } : null,
  );

  constructor(say: Shell["say"]) {
    this.#say = say;
    on("map", "changed", (state) => {
      if (this.opening) this.#told = state;
      else this.#state = state;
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

  /** Opens the map at a path, once the user has said what happens to the edits that are not saved. */
  open = async (path: string): Promise<void> => {
    this.problem = "";
    try {
      await this.#leaving(t("ask.beforeOpen"), true, (discard) =>
        this.#messages.open({ path, discard }),
      );
    } catch (error) {
      this.#fail(error);
    }
  };

  /** Reads the map again after it changed on disk. */
  reload = async (): Promise<void> => {
    try {
      const done = await this.#leaving(t("ask.beforeReload"), false, (discard) =>
        this.#messages.reload({ discard }),
      );
      if (done) this.#say(t("notice.reloaded"));
    } catch (error) {
      this.#fail(error);
    }
  };

  /** Saves the map. True when it did. */
  save = async (): Promise<boolean> => {
    if (this.saving) return false;
    sendTyped();
    this.saving = true;
    try {
      const report = await this.#messages.save();
      this.#say(savedText(report), {
        warn: report.note !== "",
        more: [...report.written, report.backup && t("notice.backup", { backup: report.backup })]
          .filter(Boolean)
          .join("\n"),
      });
      return true;
    } catch (error) {
      if (isRefusal(error, "changedOnDisk")) {
        this.question = { about: "changedOnDisk", text: error.message };
      } else {
        this.#say(t("notice.notSaved", { error: errorText(error) }), { warn: true });
      }
      return false;
    } finally {
      this.saving = false;
    }
  };

  undo = async (): Promise<void> => {
    await this.#step(this.#messages.undo, t("notice.undone"), t("notice.nothingToUndo"));
  };

  redo = async (): Promise<void> => {
    await this.#step(this.#messages.redo, t("notice.redone"), t("notice.nothingToRedo"));
  };

  async #step(step: () => Promise<boolean>, done: string, nothing: string): Promise<void> {
    try {
      this.#say((await step()) ? done : nothing);
    } catch (error) {
      this.#say(errorText(error), { warn: true });
    }
  }

  /**
   * Opens a map in place of the open one. The core refuses while that one has edits that are not saved, and then the user
   * says what happens to them. False when they chose to stay, or the save failed.
   */
  async #leaving(
    question: string,
    canSave: boolean,
    open: (discard: boolean) => Promise<MapInfo>,
  ): Promise<boolean> {
    sendTyped();
    let discard = false;
    while (!(await this.#enter(() => open(discard)))) {
      const choice = await this.#askUnsaved(question, canSave);
      if (choice === "cancel" || (choice === "save" && !(await this.save()))) return false;
      discard = choice === "discard";
    }
    return true;
  }

  // False when the core refused because of the edits that are not saved.
  async #enter(open: () => Promise<MapInfo>): Promise<boolean> {
    this.opening = true;
    try {
      this.#info = await open();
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

  #askUnsaved(text: string, canSave: boolean): Promise<Choice> {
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
    report.note,
  ]
    .filter((text) => text !== "")
    .join(" · ");
}
