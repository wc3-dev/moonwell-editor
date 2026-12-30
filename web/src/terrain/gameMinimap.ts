import { type MapInfo, part, toText } from "../bridge/index.ts";
import { type Shell, t } from "../controls/index.ts";
import { gamePicture } from "./minimap.ts";
import type { TerrainEditor } from "./terrain.svelte.ts";

const messages = part("terrain");

/** How often a picture is made at most for one save, when the map is edited while it is. */
const most = 3;

/** How long a save waits for one, in milliseconds: some file of the map may never come. */
const patience = 5000;

/** The picture that the game shows as the map's minimap, made from how the map looks now. */
export class GameMinimap {
  readonly #editor: Pick<TerrainEditor, "drawn" | "edit" | "view" | "wanted">;
  readonly #shell: Pick<Shell, "opening" | "say">;

  constructor(
    editor: Pick<TerrainEditor, "drawn" | "edit" | "view" | "wanted">,
    shell: Pick<Shell, "opening" | "say">,
  ) {
    this.#editor = editor;
    this.#shell = shell;
  }

  /** Gives the map such a picture once all of it is there, unless another map is open by then. */
  async make(): Promise<void> {
    const map = this.#editor.wanted?.map.info;
    await this.#editor.drawn.caughtUp();
    const pixels = await this.#pixels();
    if (pixels === null || !this.#isOpen(map)) return;
    const made = await this.#editor.edit(() => messages.setMinimap({ pixels }));
    if (made) this.#shell.say(t("terrain.minimapMade"));
  }

  /**
   * Has the save that comes write such a picture, when the map is another one than it was saved as. A map that this page has
   * not drawn yet, though it may have drawn the one before, keeps its own, and a save goes on without one that cannot be made,
   * or not soon: the core then says that the minimap is old until a later save has one.
   */
  readonly freshen = async (): Promise<void> => {
    const giveUp = new AbortController();
    const late = new Promise<void>((resolve) => {
      giveUp.signal.addEventListener("abort", () => resolve());
    });
    const timer = setTimeout(() => giveUp.abort(), patience);
    await Promise.race([this.#freshen(giveUp.signal), late]);
    clearTimeout(timer);
  };

  async #freshen(gaveUp: AbortSignal): Promise<void> {
    const { drawn, view, wanted } = this.#editor;
    if (drawn.scene === null || view.map !== String(wanted?.map.id)) return;
    const info = wanted?.map.info;
    const map = () => this.#editor.wanted?.map;
    try {
      if (!(await messages.minimapIsOld())) return;
      for (let tries = 1; tries <= most; tries++) {
        const state = map()?.state;
        // While another page shows, the map is drawn as it was when this one was left.
        if (this.#isOpen(info)) drawn.show(this.#editor.wanted);
        await drawn.caughtUp();
        const pixels = drawn.ready ? await this.#pixels() : null;
        // Another map has another picture, and so has this one once it is edited or an edit is undone.
        if (gaveUp.aborted || pixels === null || !this.#isOpen(info)) return;
        if (map()?.state !== state && tries < most) continue;
        await messages.keepMinimap({ pixels });
        return;
      }
    } catch {
      // The save says what is wrong with the map, if anything is.
    }
  }

  /** Whether a map is the open one still, and what is sent now is for it. */
  #isOpen(info: MapInfo | undefined): boolean {
    return this.#editor.wanted?.map.info === info && !this.#shell.opening;
  }

  async #pixels(): Promise<string | null> {
    const { drawn, view } = this.#editor;
    await view.allLoaded();
    const { edges } = view;
    const picture = await view.picture(1024);
    if (!edges || !picture) return null;
    const playable = drawn.scene?.bounds?.playable ?? edges;
    return toText(gamePicture(picture, edges, playable));
  }
}
