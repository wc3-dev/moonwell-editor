import { type AreaName, t } from "../controls/index.ts";
import { remember, remembered } from "../settings/index.ts";

/** What a sentence calls them. */
export const areaNames: Readonly<Record<AreaName, string>> = {
  contents: t("areas.contents"),
  shelf: t("areas.shelf"),
  inspector: t("areas.inspector"),
};

/** What is kept of an editor's areas: the sizes that are not the usual ones, and which are folded away. */
type Kept = { sizes: Partial<Record<AreaName, number>>; folded: readonly AreaName[] };

const names: readonly AreaName[] = ["contents", "shelf", "inspector"];
const usual: Readonly<Record<AreaName, number>> = { contents: 270, shelf: 230, inspector: 290 };
/** The most of a window's width that an area has while it has its usual size: the stage is the widest in a small one too. */
const share: Readonly<Partial<Record<AreaName, number>>> = { contents: 0.27, inspector: 0.25 };
export const least: Readonly<Record<AreaName, number>> = {
  contents: 160,
  shelf: 100,
  inspector: 200,
};

/** How the user has the areas of the window, for each editor on its own. `state.json` keeps it. */
export class Areas {
  readonly #page: () => string;
  #all = $state.raw<Readonly<Record<string, Kept>>>(read());
  #width = $state(window.innerWidth);

  /** @param page The id of the page that shows; "" while no map is open. */
  constructor(page: () => string) {
    this.#page = page;
    // The areas are there as long as the window is.
    window.addEventListener("resize", () => {
      this.#width = window.innerWidth;
    });
  }

  get #now(): Kept {
    return this.#all[this.#page()] ?? { sizes: {}, folded: [] };
  }

  set #now(kept: Kept) {
    this.#all = { ...this.#all, [this.#page()]: kept };
  }

  size(area: AreaName): number {
    const made = this.#now.sizes[area];
    if (made !== undefined) return made;
    const part = share[area];
    return part ? Math.min(usual[area], Math.round(this.#width * part)) : usual[area];
  }

  /** Whether the user has folded an area away. */
  isFolded(area: AreaName): boolean {
    return this.#now.folded.includes(area);
  }

  /** Gives an area another size, which is not kept until `keep`. The stage has some room always. */
  resize(area: AreaName, size: number): void {
    const { sizes, folded } = this.#now;
    const most = area === "shelf" ? window.innerHeight - 200 : window.innerWidth - 500;
    const fits = Math.round(Math.max(least[area], Math.min(size, most)));
    this.#now = { sizes: { ...sizes, [area]: fits }, folded };
  }

  /** Gives an area its usual size again. */
  reset(area: AreaName): void {
    const { [area]: _, ...sizes } = this.#now.sizes;
    this.#now = { ...this.#now, sizes };
    this.keep();
  }

  /** Folds an area away, or brings it back. */
  readonly toggle = (area: AreaName): void => {
    const { sizes, folded } = this.#now;
    const others = folded.filter((each) => each !== area);
    this.#now = { sizes, folded: others.length < folded.length ? others : [...folded, area] };
    this.keep();
  };

  /** The areas that `foldAll` folded away, for each editor on its own. */
  readonly #hid = new Map<string, readonly AreaName[]>();

  /** Folds away those of some areas that show. When none of them does, it brings back what it folded away, or all of them. */
  foldAll(areas: readonly AreaName[]): void {
    const { sizes, folded } = this.#now;
    const shown = areas.filter((area) => !folded.includes(area));
    const back = this.#hid.get(this.#page()) ?? areas;
    if (shown.length > 0) this.#hid.set(this.#page(), shown);
    const now = shown.length > 0 ? [...folded, ...shown] : folded.filter((a) => !back.includes(a));
    this.#now = { sizes, folded: now };
    this.keep();
  }

  /** Brings an area back that is folded away. */
  readonly unfold = (area: AreaName): void => {
    if (this.isFolded(area)) this.toggle(area);
  };

  /** Has the next start find the areas as they are. */
  keep(): void {
    remember("areas", this.#all);
  }
}

/** What was kept. The file is the editor's own, but what is odd in it is left out all the same. */
function read(): Record<string, Kept> {
  const kept = remembered("areas");
  if (typeof kept !== "object" || kept === null) return {};
  return Object.fromEntries(Object.entries(kept).map(([page, areas]) => [page, readOne(areas)]));
}

function readOne(areas: unknown): Kept {
  const { sizes, folded } = (areas ?? {}) as { sizes?: Record<string, unknown>; folded?: unknown };
  const sized = names.flatMap((name) => {
    const size = sizes?.[name];
    return typeof size === "number" && size >= least[name] ? [[name, size] as const] : [];
  });
  return {
    sizes: Object.fromEntries(sized),
    folded: Array.isArray(folded) ? names.filter((name) => folded.includes(name)) : [],
  };
}
