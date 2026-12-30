import type { MapView } from "../../mapView/index.ts";
import { type Box, boxOf } from "../choosing.ts";
import { type Drag, isDragged, onView, type Press } from "./hand.ts";

/** A box drawn round what is to be chosen on the view. */
export class Boxing implements Drag {
  box = $state.raw<Box | null>(null);
  readonly #view: MapView;
  readonly #start: Press;
  readonly #done: (box: Box | null) => void;

  /** @param done Takes the box in the end; null after a click. */
  constructor(view: MapView, start: Press, done: (box: Box | null) => void) {
    this.#view = view;
    this.#start = start;
    this.#done = done;
  }

  move(to: Press): void {
    const box = () => boxOf(onView(this.#view, this.#start), onView(this.#view, to));
    this.box = isDragged(this.#start, to) ? box() : null;
  }

  end(): void {
    this.#done(this.box);
  }
}
