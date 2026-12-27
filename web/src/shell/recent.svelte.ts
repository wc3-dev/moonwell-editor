import { type MapInfo, part, type RecentMap } from "../bridge/index.ts";

const messages = part("settings");

/** The maps opened last, the latest first. One that is gone stays until the user takes it off. */
export class Recent {
  /** Null until they are known. */
  maps = $state.raw<readonly RecentMap[] | null>(null);
  #asked = false;

  /** Asks the core for them, the first time. */
  async load(): Promise<void> {
    if (this.#asked) return;
    this.#asked = true;
    try {
      this.maps = await messages.recentMaps();
    } catch {
      this.maps = [];
    }
  }

  /** A map was opened, which is the latest now. The core keeps that itself. */
  opened(info: MapInfo | undefined): void {
    if (!info || !this.maps) return;
    const { path, archive } = info;
    this.maps = [{ path, found: true, archive }, ...this.maps.filter((map) => map.path !== path)];
  }

  /** Takes one off. */
  async forget({ path }: RecentMap): Promise<void> {
    this.maps = await messages.forgetMap({ path });
  }
}
