import { allLayers, type CameraWays } from "../mapView/index.ts";
import { remember, remembered } from "../settings/index.ts";
import { noon } from "./drawnMap.svelte.ts";

/** A colour 0xRRGGBB as it was remembered; null for anything else. */
const colorIn = (kept: unknown): number | null =>
  Number.isInteger(kept) && Number(kept) >= 0 && Number(kept) <= 0xffffff ? Number(kept) : null;

/** How fast the camera flies until the user sets it otherwise, in the map's units a second: over a small map in some seconds. */
export const usualSpeed = 2000;

const speedIn = (kept: unknown): number =>
  typeof kept === "number" && kept > 0 && Number.isFinite(kept) ? kept : usualSpeed;

/** How the user looks at the map, whatever map is open: how the camera may move, and what lies over the view. */
export class Sight {
  /** How the camera may move. */
  ways = $state.raw<CameraWays>({ limited: true, locked: false });
  /** Whether the bars of the game's cinematics lie over the view. */
  letterbox = $state(false);
  /** The hour the map is lit at, 0 to 24. Noon whenever the editor starts, as that is what a map is worked on in. */
  hour = $state(noon);
  #gizmo = $state(remembered("showsGizmo") === true);
  #gridColor = $state(colorIn(remembered("gridColor")) ?? allLayers.gridColor);
  #flySpeed = $state(speedIn(remembered("flySpeed")));

  /**
   * Whether the gizmo is on what is chosen. Off until the user shows it, and remembered (mdlsvensson, 2026-12-25). The game's
   * selection circles are there either way, faint under the gizmo.
   */
  get gizmo(): boolean {
    return this.#gizmo;
  }

  set gizmo(on: boolean) {
    this.#gizmo = on;
    remember("showsGizmo", on);
  }

  /** The colour of the grid's lines, 0xRRGGBB: World Editor's white until the user sets another, and remembered. */
  get gridColor(): number {
    return this.#gridColor;
  }

  set gridColor(color: number) {
    this.#gridColor = color;
    remember("gridColor", color);
  }

  /** How fast the camera flies, in the map's units a second: remembered. */
  get flySpeed(): number {
    return this.#flySpeed;
  }

  set flySpeed(speed: number) {
    this.#flySpeed = speed;
    remember("flySpeed", speed);
  }

  readonly switchLimit = (): void => {
    this.ways = { ...this.ways, limited: !this.ways.limited };
  };

  readonly switchLock = (): void => {
    this.ways = { ...this.ways, locked: !this.ways.locked };
  };
}
