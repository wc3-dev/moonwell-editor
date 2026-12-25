import type {
  CameraMark,
  CornerArea,
  PlacedThing,
  RegionMark,
  ThingKind,
} from "../bridge/index.ts";
import { sendTyped } from "../controls/index.ts";
import type { Mark } from "../mapView/index.ts";
import type { DrawnMap } from "./drawnMap.svelte.ts";

/**
 * What the user has chosen on the map: placed things, a region or a camera, or a piece of the ground. The first three are kept
 * by their numbers, so they are as the map has them now, and what is gone from the map is not chosen. Nor are things of a kind
 * that does not show, until it does again.
 *
 * What is typed beside the map is for what is chosen, so it is sent before that is another.
 */
export class Chosen {
  readonly #drawn: Pick<DrawnMap, "scene" | "things">;
  readonly #kinds: () => ReadonlySet<ThingKind>;
  #numbers = $state.raw<readonly number[]>([]);
  #mark = $state.raw<Mark | null>(null);
  /** The piece of the ground; null for none. */
  area = $state.raw<CornerArea | null>(null);

  /** The placed things, in the order they were chosen. */
  readonly things: readonly PlacedThing[] = $derived.by(() =>
    this.#numbers
      .map((number) => this.#drawn.things.get(number))
      .filter((thing) => !!thing)
      .filter(({ kind }) => this.#kinds().has(kind)),
  );
  readonly numbers: number[] = $derived(this.things.map(({ number }) => number));
  /** The doodads and destructables among them, whose size and height can be set. */
  readonly doodads: number[] = $derived(
    this.things
      .filter(({ kind }) => kind === "doodad" || kind === "destructable")
      .map(({ number }) => number),
  );

  readonly region: RegionMark | null = $derived.by(() => {
    if (this.#mark?.kind !== "region") return null;
    const { number } = this.#mark;
    return this.#drawn.scene?.regions.find((region) => region.number === number) ?? null;
  });
  readonly camera: CameraMark | null = $derived.by(() => {
    if (this.#mark?.kind !== "camera") return null;
    const { number } = this.#mark;
    return this.#drawn.scene?.cameras.find((camera) => camera.number === number) ?? null;
  });

  /** @param kinds The kinds of things that show. */
  constructor(drawn: Pick<DrawnMap, "scene" | "things">, kinds: () => ReadonlySet<ThingKind>) {
    this.#drawn = drawn;
    this.#kinds = kinds;
  }

  /** Chooses the placed things with these numbers, in place of those chosen before. */
  choose(numbers: readonly number[]): void {
    sendTyped();
    this.#numbers = numbers;
  }

  /** The region or camera chosen; null for none. */
  get mark(): Mark | null {
    return this.region || this.camera ? this.#mark : null;
  }

  set mark(mark: Mark | null) {
    sendTyped();
    this.#mark = mark;
  }

  /** Lets go of everything, once another map is open. What is typed still was for the one before. */
  clear(): void {
    this.#numbers = [];
    this.#mark = null;
    this.area = null;
  }
}
