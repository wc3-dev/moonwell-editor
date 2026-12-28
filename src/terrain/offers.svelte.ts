import {
  FromMap,
  type Palette,
  type PlacePlayer,
  type PlaceType,
  part,
  type ThingKind,
  type WeatherKind,
} from "../bridge/index.ts";
import type { Shell } from "../controls/index.ts";
import { settings } from "../settings/index.ts";
import type { DrawnMap } from "./drawnMap.svelte.ts";
import type { Tools } from "./tools.svelte.ts";

const messages = part("terrain");

/** What the open map offers the tools: its tiles, its players, the type a click places. */
export class Offers {
  readonly #tools: () => Tools;
  readonly #palettes;
  readonly #types;
  readonly #playersOf;
  readonly #weathersOf;
  readonly #soundsOf;
  /** What the map's tileset is made of. */
  readonly tileset;
  /** The map's item tables and random groups. */
  readonly tables;
  /** Everything there is to know of one placed thing. */
  readonly properties;

  constructor(shell: Pick<Shell, "map">, drawn: Pick<DrawnMap, "scenes">, tools: () => Tools) {
    this.#tools = tools;
    // Another list of tiles comes with a whole new scene.
    this.#palettes = new FromMap(shell, () => drawn.scenes, messages.palette);
    this.#types = new FromMap(shell, ["objects", "imports"], messages.placeType);
    this.#playersOf = new FromMap(shell, [], () => messages.players());
    this.#weathersOf = new FromMap(shell, [], () => messages.weathers());
    this.#soundsOf = new FromMap(shell, ["sounds"], () => messages.sounds());
    this.tileset = new FromMap(shell, ["terrain", "imports"], messages.tileset);
    this.tables = new FromMap(shell, ["terrain"], () => messages.tables());
    this.properties = new FromMap(shell, ["terrain", "objects", "imports"], messages.properties);
  }

  /** The tiles and cliff types there are; null until they are known. */
  readonly palette: Palette | null = $derived.by(() =>
    this.#palettes.get({ mode: settings.graphicsMode }),
  );

  /** The players that things can belong to. */
  readonly players: PlacePlayer[] = $derived.by(() => this.#playersOf.get({}) ?? []);

  readonly #placing = $derived.by(() => ({
    mode: settings.graphicsMode,
    ...this.#tools().placing,
  }));

  /** How the type to place looks and where it can stand; null for none, and until it is known. */
  readonly placeType: PlaceType | null = $derived.by(() =>
    this.#placing.typeId ? this.#types.get(this.#placing) : null,
  );

  /** How a type looks that is not the one to place; null until it is known. */
  typeOf(kind: ThingKind, typeId: string, owner: number): PlaceType | null {
    return this.#types.get({ mode: settings.graphicsMode, kind, typeId, owner });
  }

  /** Why some of it could not be had; "" when all could. */
  readonly problem: string = $derived.by(
    () =>
      this.#palettes.problem({ mode: settings.graphicsMode }) ||
      this.#playersOf.problem({}) ||
      (this.#placing.typeId ? this.#types.problem(this.#placing) : ""),
  );

  /** The weathers a region can have. */
  readonly weathers: WeatherKind[] = $derived.by(() => this.#weathersOf.get({}) ?? []);

  /** The names of the map's sounds. */
  readonly sounds: string[] = $derived.by(() => this.#soundsOf.get({}) ?? []);
}
