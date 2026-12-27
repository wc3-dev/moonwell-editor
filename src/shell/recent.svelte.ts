import { type MapInfo, part, type RecentMap } from "../bridge/index.ts";

const messages = part("settings");

/** How many the core keeps (SettingsFolder.cs). */
const most = 10;

/** Whether two paths are of one map: Windows goes by no letter case. */
export const isSamePath = (one: string, other: string): boolean =>
  one.toLowerCase() === other.toLowerCase();

/** The maps opened last, the latest first. One that is gone stays until the user takes it off. */
export class Recent {
  /** Null until they are known. */
  maps = $state.raw<readonly RecentMap[] | null>(null);
  // Counts what the core was asked: only its last answer is as things are now.
  #asked = 0;
  // Those opened since then, which its answer may not have.
  #opened: RecentMap[] = [];

  /** Asks the core for them, and which of them are there: a drive can come and go, as can a map. */
  async load(): Promise<void> {
    await this.#take(messages.recentMaps().catch(() => this.maps ?? []));
  }

  /** Whether one is there now. */
  async isThere({ path }: RecentMap): Promise<boolean> {
    await this.load();
    return this.maps?.some((map) => map.found && isSamePath(map.path, path)) === true;
  }

  /** A map was opened, which is the latest now. The core keeps that itself. */
  opened(info: MapInfo | undefined): void {
    if (!info) return;
    const { path, archive } = info;
    const map = { path, found: true, archive };
    this.#opened.push(map);
    if (this.maps) this.maps = withFirst(this.maps, map);
  }

  /** Takes one off. */
  async forget({ path }: RecentMap): Promise<void> {
    await this.#take(messages.forgetMap({ path }));
  }

  async #take(answer: Promise<readonly RecentMap[]>): Promise<void> {
    const asked = ++this.#asked;
    this.#opened = [];
    const maps = await answer;
    if (asked === this.#asked) this.maps = this.#opened.reduce(withFirst, maps);
  }
}

/** The list once a map was opened. */
function withFirst(maps: readonly RecentMap[], map: RecentMap): readonly RecentMap[] {
  const others = maps.filter(({ path }) => !isSamePath(path, map.path));
  return [map, ...others.slice(0, most - 1)];
}
