import type { Place, Subject } from "../controls/index.ts";

/** A place the user has been to, and the subject whose page showed it. */
export type Visit = { place: Place; subject: Subject | undefined };
/** A visit, and how many steps it is from here: `move` goes there by them. */
export type Step = { visit: Visit; by: number };

const most = 100;

/** The places the user has been to, for back and forward, as a browser keeps them. */
export class History {
  #visits = $state.raw<Visit[]>([]);
  // Which of them the user is at, or was at last.
  #at = $state(-1);
  // The subject whose page shows.
  #shown = $state.raw<Subject | undefined>();
  /** Whether the user has left that place for a page without one, such as the map. */
  readonly #away = $derived.by(() => {
    const last = this.#visits[this.#at];
    return last !== undefined && last.subject !== this.#shown;
  });

  /** The visits before this one, the nearest first. From a page without a place the first of them is the one seen last. */
  readonly behind: Step[] = $derived(
    this.#there(
      this.#visits.slice(0, Math.max(0, this.#away ? this.#at + 1 : this.#at)).reverse(),
      this.#away ? undefined : this.#visits[this.#at]?.place.key,
    ).map((visit, index) => ({ visit, by: -index - 1 })),
  );
  /** Those the user went back from, the nearest first. */
  readonly ahead: Step[] = $derived(
    this.#there(this.#visits.slice(this.#at + 1), this.#visits[this.#at]?.place.key).map(
      (visit, index) => ({ visit, by: index + 1 }),
    ),
  );

  /** Those whose place is there still. When one between two visits of a place has gone, those two are one. */
  #there(visits: Visit[], from: string | undefined): Visit[] {
    let last = from;
    return visits.filter(({ place }) => {
      if (place.key === last || place.there?.() === false) return false;
      last = place.key;
      return true;
    });
  }

  /** The page of a subject shows. With another page the user leaves the place, though the other has none. */
  shows(subject: Subject | undefined): void {
    if (subject !== this.#shown) this.#leave();
    this.#shown = subject;
  }

  /** Has the place that the user is at keep what it wants to. One that they have left already has done that. */
  #leave(): void {
    if (!this.#away) this.#visits[this.#at]?.place.leave?.();
  }

  /** The user is at a place now. What lay ahead is gone. */
  visit(visit: Visit): void {
    const here = this.#visits[this.#at]?.place;
    this.#leave();
    this.#shown = visit.subject;
    if (here?.key === visit.place.key) return;
    this.#visits = [...this.#visits.slice(0, this.#at + 1), visit].slice(-most);
    this.#at = this.#visits.length - 1;
  }

  /** Goes a number of steps forward, or back when it is below 0. Undefined when there is no such place. */
  move(by: number): Visit | undefined {
    const step = [...this.behind, ...this.ahead].find((each) => each.by === by);
    if (!step) return undefined;
    this.#leave();
    this.#at = this.#visits.indexOf(step.visit);
    return step.visit;
  }

  clear(): void {
    this.#visits = [];
    this.#at = -1;
  }
}
