import { joinRules, type PieceMap, part } from "../../bridge/index.ts";
import { added, beside, type Piece, sent, sizeOf } from "./pieces.ts";

const messages = part("newMap");

/**
 * The maps that are being pieced together, and what the new one is to be like. It outlives the dialog: to lay maps out takes a while,
 * and a click beside the dialog closes it.
 */
export class Joining {
  /** The later ones lie over the earlier. */
  pieces = $state.raw<readonly Piece[]>([]);
  chosenId = $state.raw<number | null>(null);
  /** The tileset that was picked; "" for the first map's. */
  picked = $state("");
  doodads = $state(true);
  blend = $state<number>(joinRules.blend);
  lua = $state(false);
  #last = 0;

  readonly chosen = $derived(this.pieces.find(({ id }) => id === this.chosenId) ?? null);
  readonly size = $derived(sizeOf(this.pieces));
  /** The tilesets of the maps, each once. */
  readonly tilesets = $derived.by(() => {
    const all = new Map(this.#oldest.map(({ map }) => [map.tileset, map.tilesetName]));
    return [...all].map(([letter, name]) => ({ letter, name }));
  });
  readonly tileset = $derived(
    this.tilesets.find(({ letter }) => letter === this.picked)?.letter ??
      this.tilesets[0]?.letter ??
      "",
  );

  /** In the order they were added in, whichever lies on top. */
  get #oldest(): readonly Piece[] {
    return this.pieces.toSorted((one, other) => one.id - other.id);
  }

  /** Reads a map, and lays it beside the others. */
  add = async (path: string): Promise<void> => {
    this.addMap(await messages.piece({ path }));
  };

  addMap = (map: PieceMap): void => this.#put(added(this.pieces, map, ++this.#last));

  /** Puts a piece in the place of itself. */
  set = (piece: Piece): void => {
    this.pieces = this.pieces.map((each) => (each.id === piece.id ? piece : each));
  };

  /** Lays another one like the chosen beside all. */
  duplicate = (): void => {
    if (this.chosen) this.#put(beside(this.pieces, { ...this.chosen, id: ++this.#last }));
  };

  remove = (): void => {
    this.pieces = this.pieces.filter(({ id }) => id !== this.chosenId);
    this.chosenId = this.pieces.at(-1)?.id ?? null;
  };

  /** Whether the chosen one can go so many places nearer to the top. */
  canGo(by: 1 | -1): boolean {
    const at = this.pieces.findIndex(({ id }) => id === this.chosenId);
    return at >= 0 && at + by >= 0 && at + by < this.pieces.length;
  }

  /** Changes places with the one over or under it. */
  go = (by: 1 | -1): void => {
    const { chosen } = this;
    if (!chosen || !this.canGo(by)) return;
    const others = this.pieces.filter((piece) => piece !== chosen);
    this.pieces = others.toSpliced(this.pieces.indexOf(chosen) + by, 0, chosen);
  };

  /** Begins anew. How the last one was made stays. */
  clear = (): void => {
    this.pieces = [];
    this.chosenId = null;
  };

  /** What the core makes the map of, but for its place. */
  get args() {
    const { tileset, doodads, blend, lua } = this;
    return { pieces: this.pieces.map(sent), tileset, doodads, blend, lua };
  }

  #put(piece: Piece): void {
    this.pieces = [...this.pieces, piece];
    this.chosenId = piece.id;
  }
}
