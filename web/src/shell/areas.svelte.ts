import { type AreaName, t } from "../controls/index.ts";
import { remember, remembered, rememberInList } from "../settings/index.ts";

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
/**
 * What a drag changes a size by (mdlsvensson, 2026-12-28). The steps go from the usual sizes, which are a number of steps apart, so
 * that two areas can be made the same size.
 */
const step = 20;

/** The size nearest to one that is a number of steps from the usual one, from the least up to `most`. */
function stepped(area: AreaName, size: number, most = Number.POSITIVE_INFINITY): number {
  const from = usual[area];
  const steps = Math.min(Math.round((size - from) / step), Math.floor((most - from) / step));
  return from + Math.max(steps, Math.ceil((least[area] - from) / step)) * step;
}

/**
 * How the user has the areas of the window, for each editor on its own. `state.json` keeps it, and another window of the editor may
 * have changed other areas there since.
 */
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

  /** Gives an area the size that is a step nearest to one, not kept until `keep`. The stage has some room always. */
  resize(area: AreaName, size: number): void {
    const { sizes, folded } = this.#now;
    const most = area === "shelf" ? window.innerHeight - 200 : window.innerWidth - 500;
    this.#now = { sizes: { ...sizes, [area]: stepped(area, size, most) }, folded };
  }

  /** Gives an area its usual size again. */
  reset(area: AreaName): void {
    const { [area]: _, ...sizes } = this.#now.sizes;
    this.#now = { ...this.#now, sizes };
    this.keep(area);
  }

  /** Folds an area away, or brings it back. */
  readonly toggle = (area: AreaName): void => {
    this.#fold([area], !this.isFolded(area));
  };

  #fold(areas: readonly AreaName[], away: boolean): void {
    const { sizes, folded } = this.#now;
    const others = folded.filter((area) => !areas.includes(area));
    this.#now = { sizes, folded: away ? [...others, ...areas] : others };
    for (const area of areas) {
      rememberInList(["areas", this.#page(), "folded"], away ? { add: area } : { remove: area });
    }
  }

  /** The areas that `foldAll` folded away, for each editor on its own, and whether it has brought them back since. */
  readonly #hid = new Map<string, { areas: readonly AreaName[]; back: boolean }>();

  /** Folds away those of some areas that show. When none of them does, it brings back what it folded away, or all of them. */
  foldAll(areas: readonly AreaName[]): void {
    const page = this.#page();
    const hid = this.#hid.get(page) ?? { areas, back: true };
    const shown = areas.filter((area) => !this.isFolded(area));
    if (shown.length > 0) {
      // Others are away still when the page did not have these then.
      const before = hid.back ? [] : hid.areas.filter((area) => this.isFolded(area));
      this.#hid.set(page, { areas: [...before, ...shown], back: false });
      this.#fold(shown, true);
    } else {
      this.#hid.set(page, { areas: hid.areas, back: true });
      this.#fold(hid.areas, false);
    }
  }

  /** Brings an area back that is folded away. */
  readonly unfold = (area: AreaName): void => {
    if (this.isFolded(area)) this.toggle(area);
  };

  /** Has the next start find an area as large as it is. */
  keep(area: AreaName): void {
    remember(["areas", this.#page(), "sizes", area], this.#now.sizes[area] ?? null);
  }
}

/** What was kept, with its sizes on the steps. The file is the editor's own, but what is odd in it is left out all the same. */
function read(): Record<string, Kept> {
  const kept = remembered("areas");
  if (typeof kept !== "object" || kept === null) return {};
  return Object.fromEntries(Object.entries(kept).map(([page, areas]) => [page, readOne(areas)]));
}

function readOne(areas: unknown): Kept {
  const { sizes, folded } = (areas ?? {}) as { sizes?: Record<string, unknown>; folded?: unknown };
  const sized = names.flatMap((name) => {
    const size = sizes?.[name];
    return typeof size === "number" && size >= least[name]
      ? [[name, stepped(name, size)] as const]
      : [];
  });
  return {
    sizes: Object.fromEntries(sized),
    folded: Array.isArray(folded) ? names.filter((name) => folded.includes(name)) : [],
  };
}
