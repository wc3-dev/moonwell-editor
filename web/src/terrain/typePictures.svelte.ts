import { SvelteMap } from "svelte/reactivity";
import {
  type GraphicsMode,
  part,
  readGameFile,
  readings,
  type ThingKind,
} from "../bridge/index.ts";
import type { Shell } from "../controls/index.ts";
import { colorBehind, ModelPictures } from "../mapView/index.ts";
import { currentTheme, settings } from "../settings/index.ts";

const messages = part("terrain");

/** How wide and high a picture is, in the page's pixels. */
const size = 56;

const scaleNow = (): number => window.devicePixelRatio || 1;

/** One to draw, as it is to be, and how many of the page wait for it. */
type Wanted = {
  kind: ThingKind;
  typeId: string;
  mode: GraphicsMode;
  background: ReturnType<typeof colorBehind>;
  /** How many of the screen's pixels it is wide and high. */
  pixels: number;
  by: number;
  /** The map that it is for. */
  mapId: number | undefined;
};

/**
 * The pictures of the types of doodads and destructables, which have no icons in the game's data. One is drawn once something
 * shows it, and is kept as long as it is right: until another map opens, a file or an object changes, the user takes another
 * graphics mode, or the colour behind it or the screen's scale is another.
 */
export class TypePictures {
  readonly #shell: Pick<Shell, "map">;
  readonly #drawn = new SvelteMap<string, string | null>();
  readonly #wanted = new Map<string, Wanted>();
  /** Pictures by what is on them, as many types share a model. */
  readonly #models = new Map<string, Promise<string | null>>();
  #pictures: ModelPictures | null = null;
  #scale = $state(scaleNow());
  #busy = false;

  constructor(shell: Pick<Shell, "map">) {
    this.#shell = shell;
  }

  /** What the pictures are right for: once it is another, what shows one has to want it again. */
  readonly rightFor: string = $derived.by(() => {
    const { map } = this.#shell;
    const objects = map?.state.parts.objects?.version ?? 0;
    const field = currentTheme().colors["background.field"];
    return [map?.id, readings(), objects, settings.graphicsMode, field, this.#scale].join("|");
  });

  /** Is told when the screen that they show on may have another scale. */
  readonly rescale = (): void => {
    this.#scale = scaleNow();
  };

  #key = (kind: ThingKind, typeId: string) => `${this.rightFor}|${kind}|${typeId}`;

  /** The address of a type's picture; null for one that cannot be drawn, undefined until it is. */
  get(kind: ThingKind, typeId: string): string | null | undefined {
    return this.#drawn.get(this.#key(kind, typeId));
  }

  /**
   * Has a type's picture drawn as is right now, on the colour that an element of the page has, unless the function it gives is called
   * before its turn.
   */
  want(kind: ThingKind, typeId: string, behind: Element): () => void {
    const key = this.#key(kind, typeId);
    if (this.#drawn.has(key)) return () => {};
    const by = (this.#wanted.get(key)?.by ?? 0) + 1;
    const mode = settings.graphicsMode;
    const pixels = Math.round(size * this.#scale);
    const background = colorBehind(behind);
    const mapId = this.#shell.map?.id;
    this.#wanted.set(key, { kind, typeId, mode, background, pixels, by, mapId });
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
      // Another map is in front by now, which the core would answer for. What shows one of this one's wants it again.
      if (wanted.mapId !== this.#shell.map?.id) continue;
      try {
        const picture = await this.#pictureOf(wanted);
        // The core may have answered for the other map.
        if (wanted.mapId === this.#shell.map?.id) this.#drawn.set(key, picture);
      } catch {
        // Leave it uncached so a transient load error can retry later.
      }
    }
    this.#busy = false;
  }

  #next = (): [string, Wanted] | undefined => this.#wanted.entries().next().value;

  async #pictureOf(wanted: Wanted): Promise<string | null> {
    const { kind, typeId, mode, background, pixels } = wanted;
    const { samples } = await messages.placeType({ mode, kind, typeId, owner: 0 });
    const [sample] = samples;
    if (!sample?.model) return null;
    const shown = { path: sample.model, texture: sample.texture, mode };
    const key = [readings(), ...Object.values(shown), ...background, pixels].join("|");
    const known = this.#models.get(key);
    if (known) return known;
    this.#pictures ??= new ModelPictures(
      (path, mode, use, how) => readGameFile(path, { mode, tileset: null }, use, how),
      readings,
    );
    const made = this.#pictures.draw(shown, pixels, background);
    this.#models.set(key, made);
    made.catch(() => {
      if (this.#models.get(key) === made) this.#models.delete(key);
    });
    return made;
  }
}
