import {
  type AiEntryView,
  type AiRace,
  FromMap,
  type ImportUses,
  inSystemDialog,
  isRefusal,
  part,
} from "../bridge/index.ts";
import { type Shell, sayWhy, sendTyped, t, tried } from "../controls/index.ts";
import { settings } from "../settings/index.ts";
import type { AiEditor } from "./editor.svelte.ts";

const messages = part("ai");
const files = part("imports");

/** The files that the AIs are in: opening and closing them, putting them into the map and taking them from it, and their scripts. */
export class AiFiles {
  readonly #editor: AiEditor;
  readonly #shell: Shell;
  readonly #uses: FromMap<{ paths: string[] }, ImportUses[]>;
  /** Goes up as a file is opened or closed, which is no change of the map. */
  #opened = $state(0);
  #moving: Promise<boolean> | null = null;

  constructor(editor: AiEditor, shell: Shell) {
    this.#editor = editor;
    this.#shell = shell;
    this.#uses = new FromMap(shell, ["imports", "triggers"], files.uses);
  }

  /** Another number each time a file was opened or closed. */
  get opened(): number {
    return this.#opened;
  }

  readonly open = (): Promise<boolean> => this.#opens(inSystemDialog(() => messages.open({})));

  /** Makes a new AI in the map. */
  readonly create = (race: AiRace): Promise<boolean> => this.#opens(messages.create({ race }));

  /** Whether the AI is in a file beside the map, which can be put into it or closed. */
  get isBeside(): boolean {
    const { entry } = this.#editor;
    return entry !== null && !entry.inMap;
  }

  /** Puts the AI of a file into the map, and goes on with that one. A file that is there is asked about first. */
  readonly addToMap = async (entry = this.#editor.entry, replace = false): Promise<void> => {
    sendTyped();
    this.#editor.here.adding = null;
    if (entry && !entry.inMap)
      await this.#opens(messages.addToMap({ id: entry.id, replace }), entry);
  };

  /** Gives the AI another path in the map. What starts its script follows, and so does the page (`AiNumbers`). */
  readonly setPath = (path: string): Promise<boolean> => {
    const moving = this.#editor.change((id) => messages.setPath({ id, path }));
    this.#moving = moving;
    void moving.finally(() => {
      if (this.#moving === moving) this.#moving = null;
    });
    return moving;
  };

  /** Ends once the page has the new path of an AI that is getting one: until then the core may know it by that already. Null for none. */
  get moving(): Promise<boolean> | null {
    return this.#moving;
  }

  /** An AI as it is once it has the path that it is getting; null once it is gone. */
  async moved(entry: AiEntryView): Promise<AiEntryView | null> {
    const { numbers } = this.#editor.here;
    const number = numbers.of(entry.id);
    await this.#moving;
    // Another map may have been opened meanwhile, whose AIs have numbers of their own.
    return numbers === this.#editor.here.numbers ? this.#editor.entryOf(number) : null;
  }

  /** Takes an AI from the map, with its script. One that something starts is asked about first, unless the settings have it ask nothing. */
  readonly removeFromMap = async (ai: AiEntryView, sure = false): Promise<void> => {
    const { here } = this.#editor;
    sendTyped();
    here.removing = null;
    const entry = this.moving ? await this.moved(ai) : ai;
    if (!entry) return;
    if (!sure && settings.confirm) {
      const starters = await this.#startersOf(entry.id);
      // Another map may have been opened meanwhile, which can have an AI at the same path.
      if (here !== this.#editor.here) return;
      if (starters.length > 0) {
        here.removing = { entry, starters };
        return;
      }
    }
    await this.#editor.edit(messages.removeFromMap({ id: entry.id }));
  };

  /** Saves the AI in another file, and goes on with that. */
  readonly copy = async (): Promise<void> => {
    const entry = await this.#typed();
    if (entry) await this.#opens(inSystemDialog(() => messages.copy({ id: entry.id })));
  };

  /** The AI that is picked, once what is typed for it is sent; null for none. */
  async #typed(): Promise<AiEntryView | null> {
    const { entry } = this.#editor;
    sendTyped();
    return entry && this.moving ? this.moved(entry) : entry;
  }

  /** Goes on with the AI that a message gives. True when there is one. */
  async #opens(
    opening: Promise<string | null>,
    adding: AiEntryView | null = null,
  ): Promise<boolean> {
    const { here } = this.#editor;
    try {
      const id = await opening;
      if (id === null) return false;
      this.#opened++;
      await this.#editor.haveEntries();
      // Another map may have been opened meanwhile.
      if (here === this.#editor.here) this.#editor.show(this.#editor.section, null, id);
      return true;
    } catch (error) {
      if (adding && isRefusal(error, "pathTaken")) here.adding = adding;
      else sayWhy(this.#shell, error);
      return false;
    }
  }

  /** Closes a file. One with changes that are not saved is asked about first, unless the settings have it ask nothing. */
  readonly close = async (entry: AiEntryView, discard = false): Promise<void> => {
    const { here } = this.#editor;
    // Its changes are asked about, and what is typed is one.
    sendTyped();
    here.closing = null;
    try {
      await messages.close({ id: entry.id, discard: discard || !settings.confirm });
      this.#opened++;
    } catch (error) {
      if (isRefusal(error, "aiUnsaved")) here.closing = entry;
      else sayWhy(this.#shell, error);
    }
  };

  // Their scripts.

  /** The names of what starts the script that shows, or that of the AI, as triggers do; null until that is there, and outside the map. */
  get starters(): string[] | null {
    const { ai, scripts } = this.#editor;
    const path = scripts.shown ?? ai?.script?.path;
    const uses = path === undefined ? null : this.#uses.get({ paths: [path] });
    return uses && namesOf(uses);
  }

  /** What starts the script of an AI in the map; nothing when the core cannot say it, as of one that it cannot read. */
  async #startersOf(id: string): Promise<string[]> {
    try {
      const { script } = await messages.view({ id });
      return script ? namesOf(await files.uses({ paths: [script.path] })) : [];
    } catch {
      return [];
    }
  }

  /** Makes the script of the AI anew, whatever is there. */
  readonly writeScript = (): Promise<boolean> =>
    this.#editor.change((id) => messages.writeScript({ id }));

  readonly exportScript = async (): Promise<void> => {
    const entry = await this.#typed();
    if (!entry) return;
    await tried(this.#shell, async () => {
      const path = await inSystemDialog(() => messages.exportScript({ id: entry.id }));
      if (path !== null) this.#shell.say(t("ai.exported", { path }));
    });
  };
}

function namesOf(uses: readonly ImportUses[]): string[] {
  return [...new Set(uses.flatMap((each) => each.uses).map(({ name, file }) => name || file))];
}
