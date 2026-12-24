import type { MapPick, Picked } from "../controls/index.ts";
import type { DrawnMap } from "./drawnMap.svelte.ts";
import type { Found } from "./found.ts";

/** Something that another page has the user point at on the map (`Subject.pick`). */
export class Pointing {
  /** What it is; null when nothing is asked for. */
  what = $state.raw<MapPick | null>(null);
  #answer: ((picked: Picked | null) => void) | null = null;

  /** Asks for something. What was asked for before, and is still waited for, is given up. */
  readonly ask = (what: MapPick): Promise<Picked | null> => {
    this.giveUp();
    this.what = what;
    return new Promise((resolve) => {
      this.#answer = resolve;
    });
  };

  readonly giveUp = (): void => this.#end(null);

  /** The user clicked something, which is what was asked for. */
  take(found: Found, map: Pick<DrawnMap, "scene" | "things">): void {
    const script = found.what === "ground" ? "" : scriptOf(found, map);
    if (found.what === "ground") this.#end({ x: found.x, y: found.y });
    else if (script) this.#end({ script });
  }

  #end(picked: Picked | null): void {
    const answer = this.#answer;
    this.#answer = null;
    this.what = null;
    answer?.(picked);
  }
}

function scriptOf(
  found: Exclude<Found, { what: "ground" }>,
  { scene, things }: Pick<DrawnMap, "scene" | "things">,
): string {
  if (found.what === "thing") return things.get(found.number)?.ref ?? "";
  const { kind, number } = found.mark;
  const marks = (kind === "region" ? scene?.regions : scene?.cameras) ?? [];
  return marks.find((mark) => mark.number === number)?.ref ?? "";
}
