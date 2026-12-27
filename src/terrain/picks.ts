import type { Mark } from "../mapView/index.ts";
import type { TableMark } from "./tables.svelte.ts";
import type { TerrainEditor } from "./terrain.svelte.ts";

/**
 * What the user picks from the lists beside the map. It is chosen, with tools in hand that can work on it, and shows on the map
 * even where it or its kind was hidden. While another page has the user point at something, that page gets it.
 */
export class Picks {
  readonly #editor: TerrainEditor;

  constructor(editor: TerrainEditor) {
    this.#editor = editor;
  }

  things(numbers: readonly number[]): void {
    const { chosen, clip, drawn, hidden, layers, pointing, tools } = this.#editor;
    const things = numbers.flatMap((number) => drawn.things.get(number) ?? []);
    const [first] = things;
    if (pointing.what) {
      if (first?.kind === pointing.what) {
        pointing.take({ what: "thing", number: first.number }, drawn);
      }
      return;
    }
    if (tools.group !== "place" && !tools.selects) this.#editor.use("select");
    clip.stop();
    chosen.area = null;
    if (numbers.some((number) => hidden.has(number))) {
      const picked = new Set(numbers);
      this.#editor.hidden = new Set([...hidden].filter((number) => !picked.has(number)));
    }
    if (things.some(({ kind }) => !layers.kinds.has(kind))) {
      const kinds = new Set([...layers.kinds, ...things.map(({ kind }) => kind)]);
      this.#editor.layers = { ...layers, kinds };
    }
    chosen.choose(numbers);
  }

  regions(numbers: readonly number[]): void {
    const { chosen, pointing } = this.#editor;
    const [number] = numbers;
    if (number === undefined) chosen.mark = null;
    else this.mark({ kind: "region", number });
    if (numbers.length > 1 && !pointing.what) chosen.chooseRegions(numbers);
  }

  /** A region or a camera. */
  mark(mark: Mark): void {
    const { chosen, drawn, layers, pointing, tools } = this.#editor;
    if (pointing.what) {
      if (mark.kind === pointing.what) pointing.take({ what: "mark", mark }, drawn);
      return;
    }
    const group = mark.kind === "region" ? "regions" : "cameras";
    if (tools.group !== group && !tools.selects) this.#editor.use(group);
    if (!layers[group]) this.#editor.layers = { ...layers, [group]: true };
    chosen.mark = mark;
  }

  /** An item table or a random group, whose values show then. */
  table(table: TableMark): void {
    this.#editor.use("select");
    this.#editor.chosen.choose([]);
    this.#editor.chosen.table = table;
  }
}
