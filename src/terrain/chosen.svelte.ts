import type { CameraMark, CornerArea, PlacedThing, RegionMark } from "../bridge/index.ts";
import { sendTyped } from "../controls/index.ts";
import type { Mark } from "../mapView/index.ts";
import type { DrawnMap } from "./drawnMap.svelte.ts";
import type { TableMark } from "./tables.svelte.ts";

/**
 * What the user has chosen on the map: placed things, regions, a camera, a piece of the ground, or a table of the map's. The first three are kept
 * by their numbers, so they are as the map has them now, and what is gone from the map is not chosen. Nor are things that
 * do not show, until they do again. There are things chosen or marks, never both.
 *
 * What is typed beside the map is for what is chosen, so it is sent before that is another.
 */
export class Chosen {
  readonly #drawn: Pick<DrawnMap, "scene" | "things">;
  readonly #shows: (thing: PlacedThing) => boolean;
  #numbers = $state.raw<readonly number[]>([]);
  /** Regions, or one camera. */
  #marks = $state.raw<readonly Mark[]>([]);
  /** The item table or random group, which is not on the map itself; null for none. */
  table = $state.raw<TableMark | null>(null);
  /** The piece of the ground; null for none. */
  area = $state.raw<CornerArea | null>(null);

  /** The placed things, in the order they were chosen. */
  readonly things: readonly PlacedThing[] = $derived.by(() =>
    this.#numbers
      .map((number) => this.#drawn.things.get(number))
      .filter((thing) => !!thing)
      .filter((thing) => this.#shows(thing)),
  );
  readonly numbers: number[] = $derived(this.things.map(({ number }) => number));
  /** The doodads and destructables among them, whose size and height can be set. */
  readonly doodads: number[] = $derived(
    this.things
      .filter(({ kind }) => kind === "doodad" || kind === "destructable")
      .map(({ number }) => number),
  );

  /** The regions, in the order they were chosen. */
  readonly regions: readonly RegionMark[] = $derived.by(() => {
    if (!this.#marks.some(({ kind }) => kind === "region")) return [];
    const all = new Map(this.#drawn.scene?.regions.map((region) => [region.number, region]));
    return this.#marks.map(({ number }) => all.get(number)).filter((region) => !!region);
  });
  /** The region, while there is only one. */
  readonly region: RegionMark | null = $derived.by(() =>
    this.regions.length === 1 ? (this.regions[0] ?? null) : null,
  );
  readonly camera: CameraMark | null = $derived.by(() => {
    const [mark] = this.#marks;
    if (mark?.kind !== "camera") return null;
    return this.#drawn.scene?.cameras.find(({ number }) => number === mark.number) ?? null;
  });
  /** The regions, or the camera. */
  readonly marks: readonly Mark[] = $derived.by(() =>
    this.camera
      ? [{ kind: "camera", number: this.camera.number }]
      : this.regions.map(({ number }) => ({ kind: "region", number })),
  );

  /** @param shows Whether a thing shows on the map. */
  constructor(drawn: Pick<DrawnMap, "scene" | "things">, shows: (thing: PlacedThing) => boolean) {
    this.#drawn = drawn;
    this.#shows = shows;
  }

  /** Chooses the placed things with these numbers, in place of all chosen before. */
  choose(numbers: readonly number[]): void {
    sendTyped();
    this.#numbers = numbers;
    this.#marks = [];
    this.table = null;
  }

  /**
   * The region or camera chosen, the last of several; null for none. One that is set takes the place of all before, and null of
   * the marks alone.
   */
  get mark(): Mark | null {
    return this.marks.at(-1) ?? null;
  }

  set mark(mark: Mark | null) {
    this.#chooseMarks(mark ? [mark] : []);
  }

  /** Chooses the regions with these numbers, in place of those chosen before. */
  chooseRegions(numbers: readonly number[]): void {
    this.#chooseMarks(numbers.map((number) => ({ kind: "region", number })));
  }

  #chooseMarks(marks: readonly Mark[]): void {
    sendTyped();
    this.#marks = marks;
    if (marks.length > 0) this.#numbers = [];
    this.table = null;
  }

  /** Lets go of everything, once another map is open. What is typed still was for the one before. */
  clear(): void {
    this.#numbers = [];
    this.#marks = [];
    this.table = null;
    this.area = null;
  }
}
