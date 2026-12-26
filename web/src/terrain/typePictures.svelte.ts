import { SvelteMap } from "svelte/reactivity";
import { part, readGameFile, readings, type ThingKind } from "../bridge/index.ts";
import type { Shell } from "../controls/index.ts";
import { colorBehind, ModelPictures } from "../mapView/index.ts";
import { currentTheme, settings } from "../settings/index.ts";

const messages = part("terrain");

/** How wide and high a picture is, in the page's pixels. */
const size = 56;

/** One to draw, and how many of the page wait for it. */
type Wanted = { kind: ThingKind; typeId: string; behind: Element; by: number };

/**
 * The pictures of the types of doodads and destructables, which have no icons in the game's data. One is drawn once something
 * shows it, and is kept as long as it is right: until another map opens, an object changes, or the
 * user takes another graphics mode or theme.
 */
export class TypePictures {
  readonly #shell: Pick<Shell, "map">;
  readonly #drawn = new SvelteMap<string, string | null>();
  readonly #wanted = new Map<string, Wanted>();
  /** Pictures by what is on them, as many types share a model. */
  readonly #models = new Map<string, Promise<string | null>>();
  #pictures: ModelPictures | null = null;
  #busy = false;

  constructor(shell: Pick<Shell, "map">) {
    this.#shell = shell;
  }

  /** What the pictures are right for. */
  readonly #state: string = $derived.by(() => {
    const { map } = this.#shell;
    const objects = map?.state.parts.objects?.version ?? 0;
    return [map?.info.path, readings(), objects, settings.graphicsMode, currentTheme().name].join(
      "|",
    );
  });

  #key = (kind: ThingKind, typeId: string) => `${this.#state}|${kind}|${typeId}`;

  /** The address of a type's picture; null for one that cannot be drawn, undefined until it is. */
  get(kind: ThingKind, typeId: string): string | null | undefined {
    return this.#drawn.get(this.#key(kind, typeId));
  }

  /** Has a type's picture drawn, on the colour of an element, unless the function it gives is called before its turn. */
  want(kind: ThingKind, typeId: string, behind: Element): () => void {
    const key = this.#key(kind, typeId);
    if (this.#drawn.has(key)) return () => {};
    const by = (this.#wanted.get(key)?.by ?? 0) + 1;
    this.#wanted.set(key, { kind, typeId, behind, by });
    void this.#draw();
    return () => {
      const wanted = this.#wanted.get(key);
      if (!wanted) return;
      wanted.by--;
      if (wanted.by === 0) this.#wanted.delete(key);
    };
  }

  /** Draws those that are wanted, one at a time. */
  async #draw(): Promise<void> {
    if (this.#busy) return;
    this.#busy = true;
    // Those that come into view together are asked for together.
    await Promise.resolve();
    for (let next = this.#next(); next; next = this.#next()) {
      const [key, wanted] = next;
      this.#wanted.delete(key);
      this.#drawn.set(key, await this.#pictureOf(wanted).catch(() => null));
    }
    this.#busy = false;
  }

  #next = (): [string, Wanted] | undefined => this.#wanted.entries().next().value;

  async #pictureOf({ kind, typeId, behind }: Wanted): Promise<string | null> {
    const mode = settings.graphicsMode;
    const { samples } = await messages.placeType({ mode, kind, typeId, owner: 0 });
    const [sample] = samples;
    if (!sample?.model) return null;
    const shown = { path: sample.model, texture: sample.texture, mode };
    const background = colorBehind(behind);
    const key = [readings(), ...Object.values(shown), ...background].join("|");
    const known = this.#models.get(key);
    if (known) return known;
    this.#pictures ??= new ModelPictures((path, mode, use, how) =>
      readGameFile(path, { mode, tileset: null }, use, how),
    );
    const pixels = Math.round(size * (window.devicePixelRatio || 1));
    const made = this.#pictures.draw(shown, pixels, background);
    this.#models.set(key, made);
    return made;
  }
}
