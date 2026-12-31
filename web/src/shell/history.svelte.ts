import type { PageSubject, Place } from "../controls/index.ts";

/**
 * How long a visit stands. A `bare` one is of a page that shows nothing that is a place yet: the first place on that page takes over
 * from it. A `passing` one is of a page that the user only comes through on the way to something: the next place does.
 */
type Standing = "bare" | "passing";

/** A place the user has been to, and the subject whose page showed it. */
export type Visit = { place: Place; subject: PageSubject | undefined; standing?: Standing };
/** A visit, and how many steps it is from here: `move` goes there by them. */
export type Step = { visit: Visit; by: number };

const most = 100;

/** Whether two visits are of the same place: the keys are each subject's own. */
const isSame = (one: Visit | undefined, other: Visit): boolean =>
  one?.place.key === other.place.key && one.subject === other.subject;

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
    let last = this.#visits[this.#at];
    return visits.filter((visit) => {
      if (isSame(last, visit) || visit.place.there?.() === false) return false;
      last = visit;
      return true;
    });
  }

  /** Whether the user is at a page that showed nothing that is a place, when they came to it. */
  get isBare(): boolean {
    return this.#visits[this.#at]?.standing === "bare";
  }

  /** Has the place that the user is at keep what it wants to. */
  #leave(): void {
    this.#visits[this.#at]?.place.leave?.();
  }

  /** The user is at a place now. What lay ahead is gone. */
  visit(visit: Visit): void {
    const here = this.#visits[this.#at];
    this.#leave();
    if (here && !here.standing && isSame(here, visit)) {
      // The one from before can have gone, as when the map was saved as another one since.
      this.#visits = this.#visits.with(this.#at, visit);
      return;
    }
    const gives =
      here?.standing === "passing" || (here?.standing === "bare" && here.subject === visit.subject);
    this.#visits = [...this.#visits.slice(0, gives ? this.#at : this.#at + 1), visit].slice(-most);
    this.#at = this.#visits.length - 1;
  }

  /** The page that the user is at shows a place by now, which takes over from the page. What lies ahead stays. */
  settle(place: Place): void {
    const here = this.#visits[this.#at];
    if (here) this.#visits = this.#visits.with(this.#at, { place, subject: here.subject });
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
