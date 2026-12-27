import type { Place, Subject } from "../controls/index.ts";

/** A place the user has been to, and the subject whose page showed it. */
export type Visit = { place: Place; subject: Subject | undefined };
/** A visit, and how many steps it is from here: `move` goes there by them. */
export type Step = { visit: Visit; by: number };

const most = 100;

/** The places the user has been to, for back and forward, as a browser keeps them. */
export class History {
  #visits = $state.raw<Visit[]>([]);
  // Which of them the user is at.
  #at = $state(-1);

  /** The visits before this one, the nearest first. */
  readonly behind: Step[] = $derived(
    this.#there(this.#visits.slice(0, Math.max(0, this.#at)).reverse()).map((visit, index) => ({
      visit,
      by: -index - 1,
    })),
  );
  /** Those the user went back from, the nearest first. */
  readonly ahead: Step[] = $derived(
    this.#there(this.#visits.slice(this.#at + 1)).map((visit, index) => ({ visit, by: index + 1 })),
  );

  /** Those whose place is there still. When one between two visits of a place has gone, those two are one. */
  #there(visits: Visit[]): Visit[] {
    let last = this.#visits[this.#at]?.place.key;
    return visits.filter(({ place }) => {
      if (place.key === last || place.there?.() === false) return false;
      last = place.key;
      return true;
    });
  }

  /** The user is at a place now. What lay ahead is gone. */
  visit(visit: Visit): void {
    const here = this.#visits[this.#at]?.place;
    here?.leave?.();
    if (here?.key === visit.place.key) return;
    this.#visits = [...this.#visits.slice(0, this.#at + 1), visit].slice(-most);
    this.#at = this.#visits.length - 1;
  }

  /** Goes a number of steps forward, or back when it is below 0. Undefined when there is no such place. */
  move(by: number): Visit | undefined {
    const step = [...this.behind, ...this.ahead].find((each) => each.by === by);
    if (!step) return undefined;
    this.#visits[this.#at]?.place.leave?.();
    this.#at = this.#visits.indexOf(step.visit);
    return step.visit;
  }

  clear(): void {
    this.#visits = [];
    this.#at = -1;
  }
}
