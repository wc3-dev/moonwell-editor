import type { Opened, PageSubject, Place } from "../controls/index.ts";

/**
 * How long a visit stands. A `bare` one is of a page that shows nothing that is a place yet: the first place on that page takes over
 * from it. A `passing` one is of a page that the user only comes through on the way to something: the next place does.
 */
type Standing = "bare" | "passing";

/** A place the user has been to, and the subject whose page showed it. */
type Visited = { place: Place; subject: PageSubject | undefined; standing?: Standing };
/** The same, with whether it was on the map or on the campaign, and what it was called when the user left it. */
export type Visit = Visited & { of: Opened; said: string };
/** A visit, and how many steps it is from here: `move` goes there by them. */
export type Step = { visit: Visit; by: number };

const most = 100;

/** Whether two visits are of the same place: the keys are each subject's own. */
const isSame = (one: Visit | undefined, other: Visit): boolean =>
  one?.place.key === other.place.key && one.subject === other.subject && one.of === other.of;

/**
 * The places the user has been to, for back and forward, as a browser keeps them. A place on the map can say nothing of itself while
 * the user is at the campaign that is open beside it, and the other way round.
 */
export class History {
  readonly #opened: () => Opened;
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

  /** @param opened Whether the user is at the map or at the campaign. */
  constructor(opened: () => Opened = () => "map") {
    this.#opened = opened;
  }

  /** What to call a place that the user has been to. */
  nameOf({ of, place, said }: Visit): string {
    return of === this.#opened() ? place.name() : said;
  }

  /** Those whose place is there still. When one between two visits of a place has gone, those two are one. */
  #there(visits: Visit[]): Visit[] {
    let last = this.#visits[this.#at];
    return visits.filter((visit) => {
      if (isSame(last, visit)) return false;
      if (visit.of === this.#opened() && visit.place.there?.() === false) return false;
      last = visit;
      return true;
    });
  }

  /** Whether the user is at a page that showed nothing that is a place, when they came to it. */
  get isBare(): boolean {
    return this.#visits[this.#at]?.standing === "bare";
  }

  /** Has the place that the user is at keep what it wants to, before the other one of the two that are open shows. */
  leave(): void {
    const here = this.#visits[this.#at];
    // It was told already when they have come from there.
    if (here?.of !== this.#opened()) return;
    here.place.leave?.();
    this.#visits = this.#visits.with(this.#at, { ...here, said: here.place.name() });
  }

  /** The user is at a place now. What lay ahead is gone. */
  visit(visited: Visited): void {
    const visit = { ...visited, of: this.#opened(), said: "" };
    this.leave();
    const here = this.#visits[this.#at];
    if (here && !here.standing && isSame(here, visit)) {
      // The one from before can have gone, as when the map was saved as another one since.
      this.#visits = this.#visits.with(this.#at, visit);
      return;
    }
    const gives =
      here?.standing === "passing" ||
      (here?.standing === "bare" && here.subject === visit.subject && here.of === visit.of);
    this.#visits = [...this.#visits.slice(0, gives ? this.#at : this.#at + 1), visit].slice(-most);
    this.#at = this.#visits.length - 1;
  }

  /** The page that the user is at shows a place by now, which takes over from the page. What lies ahead stays. */
  settle(place: Place): void {
    const here = this.#visits[this.#at];
    if (here) {
      const { of, said, subject } = here;
      this.#visits = this.#visits.with(this.#at, { place, subject, of, said });
    }
  }

  /** The place a number of steps forward, or back when it is below 0. Undefined when there is none. */
  find(by: number): Visit | undefined {
    return [...this.behind, ...this.ahead].find((each) => each.by === by)?.visit;
  }

  /** Goes to one of the places. */
  goTo(visit: Visit): void {
    const at = this.#visits.indexOf(visit);
    if (at < 0) return;
    this.leave();
    this.#at = at;
  }

  /** Goes a number of steps forward or back. Undefined when there is no such place. */
  move(by: number): Visit | undefined {
    const visit = this.find(by);
    if (visit) this.goTo(visit);
    return visit;
  }

  /** Drops the places on the map, or those on the campaign: another one is open, or none. */
  forget(of: Opened): void {
    const stays = (visit: Visit) => visit.of !== of;
    this.#at = this.#visits.slice(0, this.#at + 1).filter(stays).length - 1;
    this.#visits = this.#visits.filter(stays);
  }
}
