import { type AiScriptTextView, FromMap, part } from "../bridge/index.ts";
import { type Place, type Shell, sayWhy, sendTyped } from "../controls/index.ts";
import { type Script, SentTexts, type SharedCode, type ToCome } from "../scripts/index.ts";
import { type AiEditor, fileOf } from "./editor.svelte.ts";

const messages = part("ai");

/** The scripts in the map that no AI is beside, such as those that somebody wrote. Each is a text. */
export class AiScripts {
  readonly code: SharedCode;
  readonly #editor: AiEditor;
  readonly #shell: Shell;
  readonly #paths: FromMap<object, string[]>;
  readonly #texts: FromMap<{ path: string }, AiScriptTextView>;
  readonly #sent: SentTexts<string>;

  readonly #map: number = $derived.by(() => this.#shell.map?.id ?? 0);

  /** Their paths; null until they are there. */
  readonly paths: string[] | null = $derived.by(() => this.#paths.get({}));

  /** The path of the one that shows, the first of them while the map has no AI; null while an AI shows, or nothing. */
  readonly shown: string | null = $derived.by(() => {
    const { entries, here } = this.#editor;
    const picked = this.paths?.find((path) => path === here.script);
    return picked ?? (entries?.length === 0 ? this.paths?.[0] : undefined) ?? null;
  });

  /** The same for Monaco; null until all of it is there. */
  readonly script: Script | null = $derived.by(() => {
    const path = this.shown;
    const view = path === null ? null : this.#texts.get({ path });
    if (path === null || !view) return null;
    const map = this.#map;
    const send = (text: string) => {
      // What Monaco has is of the map that it was opened in.
      if (map === this.#shell.map?.id) void this.#send(path, text);
    };
    const isAfter = (message: number) => this.#texts.isAfter({ path }, message);
    const text = this.#sent.newest(path, view.text, isAfter);
    const readOnly = view.problem !== null;
    return { of: "ai", id: path, map, text, language: "jass", readOnly, send };
  });

  /** Which one that is, also before it is there. */
  readonly awaited: ToCome = $derived.by(() => ({ map: this.#map, id: this.shown }));

  constructor(editor: AiEditor, shell: Shell, code: SharedCode) {
    this.#editor = editor;
    this.#shell = shell;
    this.code = code;
    this.#sent = new SentTexts(shell);
    this.#paths = new FromMap(shell, ["imports"], () => messages.scripts());
    this.#texts = new FromMap(shell, ["imports"], messages.script);
  }

  /** Why the one that shows cannot be shown or edited, or why nobody knows which there are; "" when nothing is wrong. */
  get problem(): string {
    const path = this.shown;
    if (path === null) return this.#paths.problem({});
    return this.#texts.problem({ path }) || (this.#texts.get({ path })?.problem ?? "");
  }

  readonly show = (path: string): void => {
    // What is typed is for the AI that shows still.
    sendTyped();
    this.#editor.here.script = path;
    this.#shell.visit(this.placeOf(path));
  };

  /** A script as a place to go back to. */
  placeOf(path: string): Place {
    return {
      key: `ai:${path}`,
      name: () => fileOf(path),
      note: "",
      there: () => this.paths === null || this.paths.includes(path),
      show: () => this.show(path),
    };
  }

  /** Sends the text that the user typed. What the core refuses shows until the map's files are others, and why is said. */
  async #send(path: string, text: string): Promise<void> {
    const sending = messages.setScript({ path, text });
    this.#sent.keep(path, text);
    try {
      await sending;
    } catch (error) {
      sayWhy(this.#shell, error);
    }
  }
}
