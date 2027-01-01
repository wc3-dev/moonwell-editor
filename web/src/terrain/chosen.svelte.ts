import type { CameraMark, CornerArea, PlacedThing, RegionMark } from "../bridge/index.ts";
import { sendTyped } from "../controls/index.ts";
import type { Mark } from "../mapView/index.ts";
import type { DrawnMap } from "./drawnMap.svelte.ts";
import { isDoodad } from "./limits.ts";
import type { TableMark } from "./tables.svelte.ts";

/** Some placed things. */
export type Some = {
  readonly things: readonly PlacedThing[];
  readonly numbers: number[];
  /** The doodads and destructables among them, whose size and height can be set. */
  readonly doodads: number[];
};

const numbersOf = (things: readonly PlacedThing[]) => things.map(({ number }) => number);

export const someOf = (things: readonly PlacedThing[]): Some => ({
  things,
  numbers: numbersOf(things),
  doodads: numbersOf(things.filter(isDoodad)),
});

/** What was chosen when an edit was asked for, as it is once the edits before that are made. */
export type Held = {
  /** The things as the map has them now: those that were chosen, or what the edits before made of them. */
  readonly now: Some;
  /** Other things take their place, such as their copies, and are chosen unless the user has chosen anew. */
  become(numbers: readonly number[]): void;
};

/**
 * What the user has chosen on the map: placed things, regions, a camera, a piece of the ground, or a table of the map's. The first three are kept
 * by their numbers, so they are as the map has them now, and what is gone from the map is not chosen. Nor is what
 * does not show, until it does again. There are things chosen or marks, never both.
 *
 * What is typed beside the map is for what is chosen, so it is sent before that is another.
 */
export class Chosen implements Some {
  readonly #drawn: Pick<DrawnMap, "scene" | "things">;
  readonly #shows: (thing: PlacedThing) => boolean;
  readonly #showsMarks: (kind: Mark["kind"]) => boolean;
  #numbers = $state.raw<readonly number[]>([]);
  /** Regions, or one camera. */
  #marks = $state.raw<readonly Mark[]>([]);
  /** How many times the user has chosen, to which what an edit made does not count. */
  #times = 0;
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
  readonly numbers: number[] = $derived(numbersOf(this.things));
  readonly doodads: number[] = $derived(numbersOf(this.things.filter(isDoodad)));

  /** The regions, in the order they were chosen. */
  readonly regions: readonly RegionMark[] = $derived.by(() => {
    if (!this.#marks.some(({ kind }) => kind === "region") || !this.#showsMarks("region"))
      return [];
    const all = new Map(this.#drawn.scene?.regions.map((region) => [region.number, region]));
    return this.#marks.map(({ number }) => all.get(number)).filter((region) => !!region);
  });
  /** The region, while there is only one. */
  readonly region: RegionMark | null = $derived.by(() =>
    this.regions.length === 1 ? (this.regions[0] ?? null) : null,
  );
  readonly camera: CameraMark | null = $derived.by(() => {
    const [mark] = this.#marks;
    if (mark?.kind !== "camera" || !this.#showsMarks("camera")) return null;
    return this.#drawn.scene?.cameras.find(({ number }) => number === mark.number) ?? null;
  });
  /** The regions, or the camera. */
  readonly marks: readonly Mark[] = $derived.by(() =>
    this.camera
      ? [{ kind: "camera", number: this.camera.number }]
      : this.regions.map(({ number }) => ({ kind: "region", number })),
  );

  /** What edits put in the place of what was chosen, by the list of its numbers. */
  readonly #became = new WeakMap<readonly number[], readonly number[]>();

  /**
   * @param shows Whether a thing shows on the map.
   * @param showsMarks Whether the regions or the cameras do.
   */
  constructor(
    drawn: Pick<DrawnMap, "scene" | "things">,
    shows: (thing: PlacedThing) => boolean,
    showsMarks: (kind: Mark["kind"]) => boolean,
  ) {
    this.#drawn = drawn;
    this.#shows = shows;
    this.#showsMarks = showsMarks;
  }

  /** Whether a region or camera is chosen, alone or with others. */
  has({ kind, number }: Mark): boolean {
    return this.marks.some((mark) => mark.kind === kind && mark.number === number);
  }

  /** Keeps what is chosen now for an edit that may have to wait. */
  hold(): Held {
    const [asked, showed] = [this.#numbers, this.numbers];
    const last = () => {
      let numbers = asked;
      for (let next = this.#became.get(numbers); next; next = this.#became.get(numbers)) {
        numbers = next;
      }
      return numbers;
    };
    const drawn = this.#drawn;
    return {
      get now() {
        const numbers = last();
        const there = numbers === asked ? showed : numbers;
        return someOf(there.flatMap((number) => drawn.things.get(number) ?? []));
      },
      become: (numbers) => {
        const before = last();
        const others = [...numbers];
        this.#became.set(before, others);
        if (this.#numbers === before) this.#take(others, []);
      },
    };
  }

  /** Gives what chooses the region or camera that an edit is about to make, once it is there: unless the user has chosen anew by then. */
  expect(): (mark: Mark) => void {
    const [times, { table }] = [this.#times, this];
    return (mark) => {
      if (this.#times === times && this.table === table) this.#take([], [mark]);
    };
  }

  /** Chooses the placed things with these numbers, in place of all chosen before. */
  choose(numbers: readonly number[]): void {
    this.#times++;
    this.#take(numbers, []);
  }

  #take(numbers: readonly number[], marks: readonly Mark[]): void {
    sendTyped();
    this.#numbers = numbers;
    this.#marks = marks;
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
    this.#times++;
    this.#take(marks.length > 0 ? [] : this.#numbers, marks);
  }

  /** Lets go of everything, once another map is open. What is typed still was for the one before. */
  clear(): void {
    this.#times++;
    this.#numbers = [];
    this.#marks = [];
    this.table = null;
    this.area = null;
  }
}
