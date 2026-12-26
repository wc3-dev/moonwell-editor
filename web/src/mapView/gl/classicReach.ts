/**
 * How far Classic's models reach over the ground, for the selection circles of HD and Definitive Edition, which are to be as
 * large as Classic's (mdlsvensson, 2026-12-26): many of Reforged's trees are narrower.
 */
import type { PlacedThing } from "../../bridge/index.ts";
import { groundReach } from "../model/bounds.ts";
import type { MapModel, Pose } from "../model/model.ts";
import { poseOf } from "./batches.ts";

export class ClassicReaches {
  /** By the model and its pose; null for one that Classic does not have, and until it has loaded. */
  private readonly known = new Map<string, number | null>();
  private wanted = new Map<string, PlacedThing>();

  /**
   * @param load Loads Classic's model at a path in a pose; null when there is none.
   * @param arrived Hears that more are known.
   */
  constructor(
    private readonly load: (path: string, pose: Pose) => Promise<MapModel | null>,
    private readonly arrived: () => void,
  ) {}

  /** How far the Classic model of a thing reaches at a scale of 1; null until it is known, and for none. */
  of(thing: PlacedThing): number | null {
    const key = JSON.stringify([thing.model, poseOf(thing)]);
    const reach = this.known.get(key);
    if (reach === undefined) {
      this.known.set(key, null);
      this.wanted.set(key, thing);
    }
    return reach ?? null;
  }

  /** Loads those that were asked for since the last time, all before it says that they are there. */
  async bring(): Promise<void> {
    const { wanted } = this;
    if (wanted.size === 0) return;
    this.wanted = new Map();
    const found = await Promise.all(
      [...wanted].map(async ([key, thing]) => {
        const model = await this.load(thing.model, poseOf(thing));
        if (model) this.known.set(key, groundReach(model));
        return model !== null;
      }),
    );
    if (found.includes(true)) this.arrived();
  }
}
