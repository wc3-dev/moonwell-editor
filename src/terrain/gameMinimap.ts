import { part, toText } from "../bridge/index.ts";
import { type Shell, t } from "../controls/index.ts";
import { gamePicture } from "./minimap.ts";
import type { TerrainEditor } from "./terrain.svelte.ts";

const messages = part("terrain");

/** The picture that the game shows as the map's minimap, made from how the map looks now. */
export class GameMinimap {
  readonly #editor: Pick<TerrainEditor, "drawn" | "edit" | "view" | "wanted">;
  readonly #shell: Pick<Shell, "say">;

  constructor(
    editor: Pick<TerrainEditor, "drawn" | "edit" | "view" | "wanted">,
    shell: Pick<Shell, "say">,
  ) {
    this.#editor = editor;
    this.#shell = shell;
  }

  /** Gives the map such a picture. */
  async make(): Promise<void> {
    const pixels = await this.#pixels();
    if (pixels === null) return;
    const made = await this.#editor.edit(() => messages.setMinimap({ pixels }));
    if (made) this.#shell.say(t("terrain.minimapMade"));
  }

  /**
   * Has the save that comes write such a picture, when the map is another one than it was saved as. A map that this page has
   * not drawn yet keeps its own, and a save goes on without one that cannot be made.
   */
  readonly freshen = async (): Promise<void> => {
    const { drawn, wanted } = this.#editor;
    if (drawn.scene === null) return;
    try {
      if (!(await messages.minimapIsOld())) return;
      // While another page shows, the map is drawn as it was when this one was left.
      drawn.show(wanted);
      await drawn.caughtUp();
      const pixels = drawn.ready ? await this.#pixels() : null;
      if (pixels !== null) await messages.keepMinimap({ pixels });
    } catch {
      // The save says what is wrong with the map, if anything is.
    }
  };

  async #pixels(): Promise<string | null> {
    const { drawn, view } = this.#editor;
    const { edges } = view;
    const picture = await view.picture(1024);
    if (!edges || !picture) return null;
    const playable = drawn.scene?.bounds?.playable ?? edges;
    return toText(gamePicture(picture, edges, playable));
  }
}
