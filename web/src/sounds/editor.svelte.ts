import { untrack } from "svelte";
import {
  FromMap,
  part,
  type SetSoundsArgs,
  type SoundsView,
  type SoundView,
  soundRules,
  type TriggerUses,
} from "../bridge/index.ts";
import {
  clicked,
  type Held,
  isTyping,
  PerMap,
  type Place,
  type Shell,
  sayWhy,
  sendTyped,
  t,
  tried,
} from "../controls/index.ts";
import { settings } from "../settings/index.ts";
import { Folding } from "../values/index.ts";
import { plainOf } from "./files.ts";
import { Here } from "./here.svelte.ts";
import { Playing } from "./playing.svelte.ts";
import { SoundFiles } from "./soundFiles.svelte.ts";

const messages = part("sounds");

/** Values of a sound that can be set. */
export type NewValues = Omit<SetSoundsArgs, "numbers">;

const { compare } = new Intl.Collator("en", { numeric: true, sensitivity: "base" });

/** The sound editor: the map's sounds and music, the files that can become one, and playing them. */
export class SoundEditor {
  /** The files that can become a sound. */
  readonly files: SoundFiles;
  readonly playing: Playing;
  /** Which sections of the inspector are open. */
  readonly folding = new Folding();
  readonly #shell: Shell;
  readonly #list: FromMap<object, SoundsView>;
  readonly #uses: FromMap<{ names: string[] }, TriggerUses>;

  readonly #map = $derived.by(() => this.#shell.map?.id);
  readonly #here = new PerMap(() => new Here());
  readonly #info = $derived.by(() => this.#shell.map?.info);

  /** What the user has chosen and typed here. Another map starts anew. */
  readonly here: Here = $derived.by(() => this.#here.of(this.#map));

  readonly #view = $derived.by(() => this.#list.get({}));

  /** The map's sounds and music by their names; null until they are there. */
  readonly all: SoundView[] | null = $derived.by(
    () => this.#view && [...this.#view.sounds].sort((a, b) => compare(a.name, b.name)),
  );

  /** Those of them that the filter finds, with the one renamed under it: the sounds first, and then the music. */
  readonly found: SoundView[] = $derived.by(() => {
    const { filter, numbers, renamed } = this.here;
    const words = filter.toLowerCase().split(/\s+/);
    const kept = renamed?.filter === filter && numbers.includes(renamed.number) && renamed.number;
    const all = (this.all ?? []).filter(
      ({ number, name, path }) =>
        number === kept || words.every((word) => `${name}\n${path}`.toLowerCase().includes(word)),
    );
    return [...all.filter(({ music }) => !music), ...all.filter(({ music }) => music)];
  });

  /** Those that are chosen and visible under the current filter. */
  readonly sounds: SoundView[] = $derived.by(() =>
    this.found.filter(({ number }) => this.here.numbers.includes(number)),
  );

  /** The files chosen: those of the stage, or the ones that the sounds chosen play. */
  readonly paths: string[] = $derived.by(() => {
    const { chosen } = this.files;
    return chosen.length > 0 ? chosen : [...new Set(this.sounds.map(({ path }) => path))];
  });

  /** What of the game's and the map's files the map's sounds play, by `plainOf` their paths. */
  readonly used: ReadonlySet<string> = $derived.by(
    () => new Set(this.all?.map(({ path }) => plainOf(path))),
  );

  /** Whether the user asked for the filter of the contents, until it has the cursor. */
  asksFilter = $state(false);

  constructor(shell: Shell) {
    this.#shell = shell;
    this.files = new SoundFiles(shell, this);
    this.playing = new Playing(shell, this);
    this.#list = new FromMap(shell, ["sounds"], () => messages.list());
    this.#uses = new FromMap(
      shell,
      ["sounds", "triggers"],
      async ({ names }) => (await shell.usedBy?.find(names)) ?? { users: [], emptied: [] },
    );
    // Read again, or saved as another one, the map has other numbers for its sounds.
    $effect.root(() => {
      $effect(() => {
        void this.#info;
        untrack(() => {
          this.here.forgetNumbers();
          this.playing.stopSound();
        });
      });
    });
  }

  /** Why the sounds cannot be shown or edited; "" when they can. */
  get problem(): string {
    return this.#list.problem({}) || (this.#view?.problem ?? "");
  }

  /** Whether they can be edited. */
  get editable(): boolean {
    return this.#view !== null && this.#view.problem === null;
  }

  /** The triggers that use some of the sounds: null until they are found, or with why they were not. */
  usesOf(sounds: readonly SoundView[]): { found: TriggerUses | null; problem: string } {
    const names = sounds.map(({ scriptName }) => scriptName);
    return { found: this.#uses.get({ names }), problem: this.#uses.problem({ names }) };
  }

  /** Goes to a trigger. */
  readonly showTrigger = (id: number): void => this.#shell.usedBy?.show(id);

  readonly keyOf = (command: string): string => this.#shell.keyOf(command);

  // Choosing.

  /** Chooses one of the map's sounds, or with a key held several. The stage shows its file. */
  readonly pick = (number: number, held?: Held): void => {
    const { here } = this;
    const list = this.found.map((sound) => sound.number);
    const last = typeof here.last === "number" ? here.last : null;
    const chosen = this.sounds.map((sound) => sound.number);
    this.#choose(clicked(list, chosen, last, number, held));
    if (!held?.shiftKey || last === null || !list.includes(last)) here.last = number;
    if (here.numbers.length === 1) this.#visit(here.numbers[0] ?? number);
  };

  /** Goes to one of the map's sounds, for another page. */
  readonly open = async (number: number): Promise<void> => {
    const { here } = this;
    const { map } = this.#shell;
    const { moment } = here;
    await this.#list.caughtUp({});
    if (map?.info !== this.#shell.map?.info || moment !== here.moment) return;
    const sound = this.all?.find((each) => each.number === number);
    if (!sound) return;
    if (!this.found.includes(sound)) {
      sendTyped();
      here.filter = "";
    }
    this.#choose([number]);
    here.last = number;
    this.#visit(number);
  };

  #choose(numbers: number[]): void {
    // What is typed is for the sounds that are chosen still.
    sendTyped();
    const { here } = this;
    here.numbers = numbers;
    here.paths = [];
    const [first] = this.sounds;
    if (first) this.files.reveal(first);
  }

  #visit(number: number): void {
    // The user may have gone to another page, whose place this is not.
    if (this.#shell.shows("showSounds")) this.#shell.visit(this.#placeOf(number));
  }

  /** The sound that is chosen, as a place to go back to; null for none or several. */
  readonly placeNow = (): Place | null => {
    const [sound, ...more] = this.sounds;
    return sound && more.length === 0 ? this.#placeOf(sound.number) : null;
  };

  #placeOf(number: number): Place {
    const map = this.#shell.map?.info;
    const now = () => this.all?.find((sound) => sound.number === number);
    let name = now()?.name ?? "";
    return {
      key: `sounds:${number}`,
      name: () => {
        name = now()?.name ?? name;
        return name;
      },
      note: "",
      // Read again, or saved as another one, the map has other numbers.
      there: () => this.#shell.map?.info === map && (this.all === null || now() !== undefined),
      show: () => {
        if (!this.found.some((sound) => sound.number === number)) {
          sendTyped();
          this.here.filter = "";
        }
        this.#choose([number]);
        this.here.last = number;
      },
    };
  }

  /** Goes one step back: what plays stops, or what is chosen is let go. */
  readonly letGo = (): void => {
    const { player } = this.playing;
    if (player.path) player.stop();
    else {
      sendTyped();
      this.here.numbers = [];
      this.here.paths = [];
    }
  };

  // Editing.

  /** Waits for an edit until the page shows it, and says why the core refused it. True when it worked. */
  #edit(edit: Promise<unknown>): Promise<boolean> {
    return tried(this.#shell, async () => {
      await edit;
      await this.#list.caughtUp({});
    });
  }

  /** Makes a sound or music of each file chosen, and chooses the new ones, unless the user has gone on meanwhile. */
  readonly use = async (music: boolean): Promise<void> => {
    const { here, paths } = this;
    const { map } = this.#shell;
    if (paths.length === 0 || !this.editable) return;
    const { moment } = here;
    const adding = messages.add({ paths, music });
    if (!(await this.#edit(adding))) return;
    const numbers = await adding;
    // Another map may have been opened meanwhile, whose sounds have the same numbers, or this one read again.
    if (map?.info !== this.#shell.map?.info || moment !== here.moment || isTyping()) return;
    here.filter = "";
    this.#choose(numbers);
    here.last = numbers.at(-1) ?? null;
    if (numbers.length === 1) this.#visit(numbers[0] ?? 0);
  };

  // Files of the user's.

  /** Whether files can be brought into the map. */
  get canImport(): boolean {
    return this.#shell.importer !== null && this.files.canImport;
  }

  /** Whether one file is chosen, which another can take the place of. */
  get canReplace(): boolean {
    return this.canImport && this.paths.length === 1;
  }

  /** Imports sounds that the user chooses, and chooses them on the stage, to make sounds or music of. */
  readonly import = async (): Promise<void> => {
    const { here } = this;
    const { moment } = here;
    const added = (await this.#shell.importer?.bring(soundRules.extensions)) ?? [];
    await this.files.choose(added, here, moment);
  };

  /**
   * Puts another file in the place of the one chosen. One of the game's is replaced in this map alone, for all that plays it. Any
   * kind will do: the game goes by what is in a file.
   */
  readonly replace = async (): Promise<void> => {
    const { here } = this;
    const [path] = this.paths;
    if (path === undefined || !this.canReplace) return;
    const place = (await this.files.now(path))?.path ?? path;
    // The file was chosen in this map alone.
    if (here !== this.here) return;
    if (await this.#shell.importer?.replace(place, soundRules.extensions))
      this.playing.player.stop();
  };

  /** Sets values of the sounds chosen, as one edit. */
  readonly set = async (values: NewValues): Promise<void> => {
    const numbers = this.sounds.map(({ number }) => number);
    if (numbers.length > 0) await this.#edit(messages.set({ numbers, ...values }));
  };

  /** Gives the sounds chosen the game's own values. */
  readonly reset = async (): Promise<void> => {
    const numbers = this.sounds.filter(({ changed }) => changed).map(({ number }) => number);
    if (numbers.length > 0) await this.#edit(messages.reset({ numbers }));
  };

  /** Has the user type what the contents are filtered by, and brings them back when they are folded away. */
  readonly filterContents = (): void => {
    this.#shell.unfold("contents");
    this.asksFilter = true;
  };

  /** The one sound that is chosen, also when the filter hides it; undefined for none or several. */
  get singleChosen(): SoundView | undefined {
    const { all, here, sounds } = this;
    const chosen =
      sounds.length > 0
        ? sounds
        : (all ?? []).filter(({ number }) => here.numbers.includes(number));
    return chosen.length === 1 ? chosen[0] : undefined;
  }

  /** Has the user type another name for the sound chosen, in the contents. */
  readonly startRename = (): void => {
    const sound = this.singleChosen;
    if (!sound || !this.editable) return;
    this.#shell.unfold("contents");
    if (!this.found.includes(sound)) this.here.filter = "";
    this.here.renaming = sound.number;
  };

  /** Gives a sound the name typed, or keeps the one it has when the user gave it up. */
  readonly renamed = async (number: number, name: string | null): Promise<void> => {
    this.here.renaming = null;
    if (name !== null) await this.rename(number, name);
  };

  /** Gives a sound another name, which the triggers follow. False when it was refused. */
  readonly rename = (number: number, name: string): Promise<boolean> => {
    const { here } = this;
    if (this.found.some((sound) => sound.number === number))
      here.renamed = { number, filter: here.filter };
    return this.#edit(messages.rename({ number, name: name.trim() }));
  };

  /** Deletes the sounds chosen, and asks first when triggers use them, unless the settings have it ask nothing. */
  readonly askDelete = async (): Promise<void> => {
    const { here, sounds } = this;
    const { map } = this.#shell;
    if (sounds.length === 0 || !this.editable) return;
    if (!settings.confirm) return this.delete(sounds);
    try {
      const uses = await this.#shell.usedBy?.find(sounds.map(({ scriptName }) => scriptName));
      // The numbers are of other sounds in another map, or in this one once it is read again.
      if (map?.info !== this.#shell.map?.info) return;
      if (uses && uses.users.length > 0) here.deleting = { sounds, uses };
      else await this.delete(sounds);
    } catch (error) {
      sayWhy(this.#shell, error);
    }
  };

  readonly closeDialog = (): void => {
    this.here.deleting = null;
  };

  async delete(sounds: readonly SoundView[]): Promise<void> {
    this.closeDialog();
    this.playing.stopSound();
    if (!(await this.#edit(messages.remove({ numbers: sounds.map(({ number }) => number) }))))
      return;
    const said =
      sounds.length === 1
        ? t("sounds.deletedOne", { name: sounds[0]?.name ?? "" })
        : t("sounds.deletedSeveral", { count: sounds.length });
    const key = this.keyOf("undo");
    this.#shell.say(key ? t("sounds.undoes", { said, key }) : said);
  }
}
