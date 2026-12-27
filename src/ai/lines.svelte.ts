import { part } from "../bridge/index.ts";
import type { AiEditor } from "./editor.svelte.ts";
import { type LineRow, rowsOf } from "./rows.ts";

const messages = part("ai");

/** The lines of the list on the stage: which are selected, and what is done to those. */
export class Lines {
  readonly #editor: AiEditor;

  readonly rows: LineRow[] = $derived.by(() => {
    const { ai, group, list, names } = this.#editor;
    return ai && names && list ? rowsOf(ai, names, list, group?.id ?? null) : [];
  });

  /** The places of those selected that are there still, in order. */
  readonly chosen: readonly number[] = $derived.by(() =>
    this.#editor.here.lines.filter((line) => line < this.rows.length),
  );

  constructor(editor: AiEditor) {
    this.#editor = editor;
  }

  /** The one that is selected; null for none or several. */
  get one(): number | null {
    return this.chosen.length === 1 ? (this.chosen[0] ?? null) : null;
  }

  readonly select = (lines: readonly number[], at = lines.at(-1) ?? 0): void => {
    const { condition, here } = this.#editor;
    here.lines = [...new Set(lines)].sort((one, other) => one - other);
    here.at = at;
    condition.leave();
  };

  /** Selects a line as a click or an arrow does: with Shift all up to it, with Ctrl it is added or taken away. */
  readonly pick = (line: number, { shift = false, ctrl = false } = {}): void => {
    const { at } = this.#editor.here;
    if (shift) {
      const [from, to] = [Math.min(at, line), Math.max(at, line)];
      const lines = Array.from({ length: to - from + 1 }, (_, by) => from + by);
      this.select(lines, at);
    } else if (ctrl) {
      const others = this.chosen.filter((each) => each !== line);
      this.select(others.length < this.chosen.length ? others : [...others, line], line);
    } else {
      this.select([line]);
    }
  };

  /** The place that a new line gets: after those selected, else at the end. */
  get #end(): number {
    return (this.chosen.at(-1) ?? this.rows.length - 1) + 1;
  }

  /** Forgets a group that was open and is gone, as the next new one can get its number, and would be open. */
  #forgetGroup(): void {
    if (this.#editor.list === "groups") this.#editor.here.group = null;
  }

  /** Adds a line after the one selected, and selects it. */
  async add(make: (id: string, index: number) => Promise<unknown>): Promise<void> {
    const end = this.#end;
    const { condition } = this.#editor;
    this.#forgetGroup();
    const stays = this.#editor.staying();
    if (!(await this.#editor.change((id) => make(id, end))) || !stays()) return;
    this.select([end]);
    if (this.#editor.list === "conditions") {
      condition.openFirst();
      condition.askName();
    }
  }

  /** Takes the lines selected away. Conditions that lines have are asked about first. */
  readonly remove = async (sure = false): Promise<void> => {
    const { here, place } = this.#editor;
    const indexes = [...this.chosen];
    const [first] = indexes;
    if (!place || first === undefined) return;
    here.deleting = !sure && this.usesOfChosen > 0;
    if (here.deleting) return;
    const stays = this.#editor.staying();
    if ((await this.#editor.change((id) => messages.remove({ id, place, indexes }))) && stays()) {
      const next = Math.min(first, this.rows.length - 1);
      this.select(next < 0 ? [] : [next]);
    }
  };

  /** How many lines have the conditions that are selected. */
  get usesOfChosen(): number {
    const { ai, list } = this.#editor;
    if (list !== "conditions") return 0;
    return this.chosen.reduce((sum, line) => sum + (ai?.conditions[line]?.uses ?? 0), 0);
  }

  readonly duplicate = async (): Promise<void> => {
    const { place } = this.#editor;
    const end = this.#end;
    const indexes = [...this.chosen];
    if (!place || indexes.length === 0) return;
    this.#forgetGroup();
    const stays = this.#editor.staying();
    const make = (id: string) => messages.duplicate({ id, place, indexes });
    if ((await this.#editor.change(make)) && stays()) {
      this.select(indexes.map((_, by) => end + by));
    }
  };

  /** Puts the lines selected before the one at a place. */
  readonly moveTo = async (to: number): Promise<void> => {
    const { place } = this.#editor;
    const indexes = [...this.chosen];
    if (!place || indexes.length === 0) return;
    const first = to - indexes.filter((line) => line < to).length;
    if (indexes.every((line, by) => line === first + by)) return;
    const stays = this.#editor.staying();
    const make = (id: string) => messages.move({ id, place, indexes, to });
    if ((await this.#editor.change(make)) && stays()) {
      this.select(indexes.map((_, by) => first + by));
    }
  };

  /** Moves the lines selected one up or down. */
  readonly moveBy = async (by: 1 | -1): Promise<void> => {
    const [first, last] = [this.chosen[0], this.chosen.at(-1)];
    if (first === undefined || last === undefined) return;
    const to = by < 0 ? first - 1 : last + 2;
    if (to >= 0 && to <= this.rows.length) await this.moveTo(to);
  };

  canMove(by: 1 | -1): boolean {
    if (!this.#editor.place || this.chosen.length === 0) return false;
    return by < 0 ? this.chosen[0] !== 0 : this.chosen.at(-1) !== this.rows.length - 1;
  }
}
