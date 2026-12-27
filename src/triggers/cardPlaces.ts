import { type CardMove, type CardPlace, type CardView, part } from "../bridge/index.ts";
import type { TriggerEditor } from "./editor.svelte.ts";

const messages = part("triggers");

type Fold = { id: number; folded: boolean };

/** Where the cards stand on the grid, and which of them are folded. */
export class CardPlaces {
  readonly #editor: TriggerEditor;

  constructor(editor: TriggerEditor) {
    this.#editor = editor;
  }

  readonly move = (places: CardMove[]): Promise<void> =>
    this.#place(places, null, messages.setPlaces({ places }));

  /** Folds or unfolds a card. The others keep the places they are at. Where nothing can be changed it stays so on the page alone. */
  readonly fold = async (id: number, folded: boolean, places: CardMove[]): Promise<void> => {
    const { here, readOnly } = this.#editor;
    if (readOnly)
      here.moved = new Map([...(here.moved ?? []), ...this.#at(places, { id, folded })]);
    else await this.#place(places, { id, folded }, messages.setFolded({ id, folded, places }));
  };

  // The cards stand where they were put at once: on a large grid the core's answer takes a moment.
  async #place(places: CardMove[], fold: Fold | null, sent: Promise<unknown>): Promise<void> {
    const { here } = this.#editor;
    const moved = this.#at(places, fold);
    here.moved = moved;
    await this.#editor.edit(sent);
    if (here.moved === moved) here.moved = null;
  }

  #at(places: CardMove[], fold: Fold | null): Map<number, CardPlace> {
    const folded = (id: number) =>
      fold?.id === id ? fold.folded : (this.#editor.cardOf(id)?.place?.folded ?? false);
    return new Map(places.map(({ id, x, y }) => [id, { x, y, folded: folded(id) }]));
  }
}

/** The cards at the places they were put at, until the core has them there. */
export function withPlaces(cards: CardView[], moved: Map<number, CardPlace> | null): CardView[] {
  if (!moved) return cards;
  return cards.map((card) => {
    const place = moved.get(card.id);
    return place ? { ...card, place } : card;
  });
}
