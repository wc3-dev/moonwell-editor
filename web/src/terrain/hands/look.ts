import type { MapPick } from "../../controls/index.ts";
import { type Found, foundAt } from "../found.ts";
import type { Kit } from "../kit.ts";
import { type Drag, type Hand, isDragged, type Press } from "./hand.ts";

/** No tool, while another page has the user point at something: a click gives what is under the mouse. */
export class LookHand implements Hand {
  readonly #kit: Kit;
  readonly #pick: (found: Found | null) => void;
  readonly #wanted: () => MapPick | null;

  /** @param wanted The only thing that can be picked; null for anything. */
  constructor(kit: Kit, pick: (found: Found | null) => void, wanted: () => MapPick | null) {
    this.#kit = kit;
    this.#pick = pick;
    this.#wanted = wanted;
  }

  press(from: Press): Drag {
    return {
      move: () => {},
      end: (at) => {
        if (!isDragged(from, at)) this.#pick(foundAt(this.#kit.view.under(at), this.#wanted()));
      },
    };
  }
}
