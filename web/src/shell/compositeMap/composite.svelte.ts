import {
  type CompositeOpenMapArgs,
  compositeMapRules,
  type PieceMap,
  part,
} from "../../bridge/index.ts";
import { isSamePath } from "../recent.svelte.ts";
import { added, beside, isOpen, openId, type Piece, sent, sizeOf } from "./pieces.ts";

const messages = part("newMap");

/**
 * The maps that are being pieced together in a new one, or added to the open one, and what the new one is to be like. It outlives the
 * dialog: to lay maps out takes a while, and a click beside the dialog closes it.
 */
export class Composite {
  /** The later ones lie over the earlier. */
  pieces = $state.raw<readonly Piece[]>([]);
  chosenId = $state.raw<number | null>(null);
  /** The tileset that was picked; "" for the first map's. */
  picked = $state("");
  doodads = $state(true);
  blend = $state<number>(compositeMapRules.blend);
  lua = $state(false);
  #last = 0;

  readonly chosen = $derived(this.pieces.find(({ id }) => id === this.chosenId) ?? null);
  /** The chosen one, when it is not the open map: that only goes to another place. */
  readonly other = $derived(this.chosen && !isOpen(this.chosen) ? this.chosen : null);
  /** All but the open map. */
  readonly others = $derived(this.pieces.filter((piece) => !isOpen(piece)));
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
  add = async (path: string): Promise<PieceMap> => {
    const map = await messages.piece({ path });
    this.addMap(map);
    return map;
  };

  addMap = (map: PieceMap): void => this.#put(added(this.pieces, map, ++this.#last));

  /** Lays the open map under the others, where it was before if it was there: it can be another one since. */
  layOpen = (map: PieceMap): void => {
    const before = this.pieces.find(isOpen);
    const { left, bottom } = before ?? { left: 0, bottom: 0 };
    this.pieces = [{ ...added([], map, openId), left, bottom }, ...this.others];
  };

  /** Whether the imported files of some maps come along, which holds for all pieces of a map. */
  bring = (paths: readonly string[], imports: boolean): void => {
    this.pieces = this.pieces.map((piece) =>
      !isOpen(piece) && paths.some((path) => isSamePath(path, piece.map.path))
        ? { ...piece, imports }
        : piece,
    );
  };

  /** Puts a piece in the place of itself. */
  set = (piece: Piece): void => {
    this.pieces = this.pieces.map((each) => (each.id === piece.id ? piece : each));
  };

  /** Lays another one like the chosen beside all. */
  duplicate = (): void => {
    if (this.other) this.#put(beside(this.pieces, { ...this.other, id: ++this.#last }));
  };

  remove = (): void => {
    if (!this.other) return;
    this.pieces = this.pieces.filter((piece) => piece !== this.other);
    this.chosenId = this.pieces.at(-1)?.id ?? null;
  };

  /** Whether the chosen one can go so many places nearer to the top. */
  canGo(by: 1 | -1): boolean {
    const at = this.other ? this.others.indexOf(this.other) : -1;
    return at >= 0 && at + by >= 0 && at + by < this.others.length;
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

  /** What the core makes the new map of, but for its place. */
  get args() {
    const { tileset, doodads, blend, lua } = this;
    return { pieces: this.pieces.map(sent), tileset, doodads, blend, lua };
  }

  /** What the core adds to the open map. */
  get argsForOpen(): CompositeOpenMapArgs {
    const { doodads, blend } = this;
    const { left, bottom } = this.pieces.find(isOpen) ?? { left: 0, bottom: 0 };
    return { pieces: this.others.map(sent), left, bottom, doodads, blend };
  }

  #put(piece: Piece): void {
    this.pieces = [...this.pieces, piece];
    this.chosenId = piece.id;
  }
}
