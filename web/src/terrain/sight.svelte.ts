import { allLayers } from "../mapView/index.ts";
import { remember, remembered } from "../settings/index.ts";
import { noon } from "./drawnMap.svelte.ts";

/** A colour 0xRRGGBB as it was remembered; null for anything else. */
const colorIn = (kept: unknown): number | null =>
  Number.isInteger(kept) && Number(kept) >= 0 && Number(kept) <= 0xffffff ? Number(kept) : null;

/** How fast the camera flies until the user sets it otherwise, in the map's units a second: over a small map in some seconds. */
export const usualSpeed = 2000;

const speedIn = (kept: unknown): number =>
  typeof kept === "number" && kept > 0 && Number.isFinite(kept) ? kept : usualSpeed;

/** How the user looks at the map, whatever map is open: how the camera goes, the bars over the view, the light, and the grid's colour. */
export class Sight {
  /** Whether the camera stays by the map's camera bounds. */
  limited = $state(true);
  /** Whether the camera stays at the game camera's distance and angles. */
  locked = $state(false);
  /** Whether the bars of the game's cinematics lie over every view, and not only over one through a camera of the map. */
  letterbox = $state(false);
  /** The hour the map is lit at, 0 to 24. Noon whenever the editor starts, as that is what a map is worked on in. */
  hour = $state(noon);
  #gridColor = $state(colorIn(remembered("gridColor")) ?? allLayers.gridColor);
  #flySpeed = $state(speedIn(remembered("flySpeed")));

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
}
