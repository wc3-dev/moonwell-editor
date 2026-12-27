import { part } from "../bridge/index.ts";
import { sendTyped } from "../controls/index.ts";
import { settings } from "../settings/index.ts";
import type { AiEditor } from "./editor.svelte.ts";
import { type LineRow, rowsOf, textsOf } from "./rows.ts";
import { followed, nothingSelected, type Selected } from "./selection.ts";

const messages = part("ai");

/** The lines of the list on the stage: which are selected, and what is done to those. */
export class Lines {
  readonly #editor: AiEditor;
  /** What is done to the lines just now, with all that waits for it; null for nothing. */
  #doing: Promise<void> | null = null;
  /** Where the lines selected were at last, and in which list. */
  #last: { picked: Selected; selected: Selected; texts: string[] } | null = null;

  readonly rows: LineRow[] = $derived.by(() => {
    const { ai, group, list, names } = this.#editor;
    return ai && names && list ? rowsOf(ai, names, list, group?.id ?? null) : [];
  });

  readonly #texts: string[] | null = $derived.by(() => {
    const { ai, group, list } = this.#editor;
    return ai && list ? textsOf(ai, list, group) : null;
  });

  /** What is selected of the list on the stage. It goes along with its lines, wherever an undo or a redo puts them. */
  readonly selected: Selected = $derived.by(() => {
    const { here, spot } = this.#editor;
    const { selected: picked } = here;
    const texts = this.#texts;
    if (picked.spot !== spot || !texts) return nothingSelected;
    const last = this.#last?.picked === picked ? this.#last : null;
    const selected = last ? followed(last.selected, last.texts, texts) : picked;
    this.#last = { picked, selected, texts };
    return selected;
  });

  /** The places of those selected that are there still, in order. */
  readonly chosen: readonly number[] = $derived.by(() =>
    this.selected.lines.filter((line) => line < this.rows.length),
  );

  constructor(editor: AiEditor) {
    this.#editor = editor;
  }

  /** The one that is selected; null for none or several. */
  get one(): number | null {
    return this.chosen.length === 1 ? (this.chosen[0] ?? null) : null;
  }

  readonly select = (lines: readonly number[], at = lines.at(-1) ?? 0, lead = at): void => {
    const { condition, here, spot } = this.#editor;
    // What is typed is for the line that was selected still.
    sendTyped();
    const inOrder = [...new Set(lines)].sort((one, other) => one - other);
    here.selected = { spot, lines: inOrder, at, lead };
    condition.leave();
  };

  /** Selects a line as a click or an arrow does: with Shift all up to it, with Ctrl it is added or taken away. */
  readonly pick = (line: number, { shift = false, ctrl = false } = {}): void => {
    const { at } = this.selected;
    if (shift) {
      const [from, to] = [Math.min(at, line), Math.max(at, line)];
      const lines = Array.from({ length: to - from + 1 }, (_, by) => from + by);
      this.select(lines, at, line);
    } else if (ctrl) {
      const others = this.chosen.filter((each) => each !== line);
      this.select(others.length < this.chosen.length ? others : [...others, line], line);
    } else {
      this.select([line]);
    }
  };

  /** Goes one step back: the parameter that is open closes, or the lines are let go. False when there was neither. */
  letGo(): boolean {
    const { condition } = this.#editor;
    if (condition.parameter) condition.leaveParameter();
    else if (this.chosen.length > 0) this.select([]);
    else return false;
    return true;
  }

  /** The place that a new line gets: after those selected, else at the end. */
  get #end(): number {
    return (this.chosen.at(-1) ?? this.rows.length - 1) + 1;
  }

  /** Forgets a group that was open and is gone, as the next new one can get its number, and would be open. */
  #forgetGroup(): void {
    if (this.#editor.list === "groups") this.#editor.here.group = null;
  }

  /**
   * Does one thing at a time, as the places of the lines are right only once the page shows what was done before. The first goes out at
   * once. One whose turn comes when something else shows is left out: it was for the lines that showed then.
   */
  #inTurn(edit: () => Promise<void>): Promise<void> {
    // What is typed is for the lines as they are still.
    sendTyped();
    const stays = this.#editor.staying();
    const now = () => (stays() ? edit() : undefined);
    const doing = (this.#doing?.then(now, now) ?? edit()).finally(() => {
      if (this.#doing === doing) this.#doing = null;
    });
    this.#doing = doing;
    return doing;
  }

  /** Changes the AI. True when it worked and the user has neither gone elsewhere nor selected something else meanwhile. */
  async #change(make: (id: string) => Promise<unknown>): Promise<boolean> {
    const { here } = this.#editor;
    const { selected } = here;
    const stays = this.#editor.staying();
    return (await this.#editor.change(make)) && stays() && here.selected === selected;
  }

  /** Adds a line after the one selected, and selects it. */
  add(make: (id: string, index: number) => Promise<unknown>): Promise<void> {
    return this.#inTurn(async () => {
      const end = this.#end;
      const { condition } = this.#editor;
      this.#forgetGroup();
      if (!(await this.#change((id) => make(id, end)))) return;
      this.select([end]);
      if (this.#editor.list === "conditions") {
        condition.openFirst();
        condition.askName();
      }
    });
  }

  /** Takes the lines selected away. Conditions that lines have are asked about first, unless the settings have it ask nothing. */
  readonly remove = (sure = false): Promise<void> => this.#inTurn(() => this.#remove(sure));

  async #remove(sure: boolean): Promise<void> {
    const { here, place } = this.#editor;
    const indexes = [...this.chosen];
    const [first] = indexes;
    if (!place || first === undefined) return;
    here.deleting = !sure && settings.confirm && this.usesOfChosen > 0;
    if (here.deleting) return;
    if (await this.#change((id) => messages.remove({ id, place, indexes }))) {
      const next = Math.min(first, this.rows.length - 1);
      this.select(next < 0 ? [] : [next]);
    }
  }

  /** How many lines have the conditions that are selected. */
  get usesOfChosen(): number {
    const { ai, list } = this.#editor;
    if (list !== "conditions") return 0;
    return this.chosen.reduce((sum, line) => sum + (ai?.conditions[line]?.uses ?? 0), 0);
  }

  readonly duplicate = (): Promise<void> =>
    this.#inTurn(async () => {
      const { place } = this.#editor;
      const end = this.#end;
      const indexes = [...this.chosen];
      if (!place || indexes.length === 0) return;
      this.#forgetGroup();
      if (await this.#change((id) => messages.duplicate({ id, place, indexes }))) {
        this.select(indexes.map((_, by) => end + by));
      }
    });

  /**
   * Puts the lines selected before the one at a place. While something is done to the lines already it does nothing, as that place may be
   * another by then: a key held down waits until the last step shows.
   */
  readonly moveTo = async (to: number): Promise<void> => {
    if (!this.#doing) await this.#inTurn(() => this.#moveTo(to));
  };

  async #moveTo(to: number): Promise<void> {
    const { place } = this.#editor;
    const indexes = [...this.chosen];
    if (!place || indexes.length === 0) return;
    const first = to - indexes.filter((line) => line < to).length;
    if (indexes.every((line, by) => line === first + by)) return;
    if (await this.#change((id) => messages.move({ id, place, indexes, to }))) {
      this.select(indexes.map((_, by) => first + by));
    }
  }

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
