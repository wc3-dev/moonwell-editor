/** The selection circles around the things chosen, as large as their types say, or else as far as their models reach. */
import type { mat4 } from "gl-matrix";
import type { PlacedThing } from "../../bridge/index.ts";
import { heightAt, type Shown } from "../shown.ts";
import { acrossOf, type Circle, CircleLayer } from "./circles.ts";
import type { ClassicReaches } from "./classicReach.ts";

/** How strong the circles are while they are faint. */
const faintly = 0.3;

export class ChosenCircles {
  readonly layer: CircleLayer;
  /** Whether they lie as the things stand now. */
  private laid = false;

  /**
   * @param reachOf How far a thing's model reaches over the ground; null while that is not known.
   * @param classic How far Classic's does, for HD and Definitive Edition; null in Classic itself.
   */
  constructor(
    gl: WebGL2RenderingContext,
    private readonly shown: Shown,
    private readonly reachOf: (thing: PlacedThing) => number | null,
    private readonly classic: ClassicReaches | null,
  ) {
    this.layer = new CircleLayer(gl);
  }

  /** Has them laid anew for the next frame: the things chosen, the ground or what is known of the models is another. */
  outdate(): void {
    this.laid = false;
  }

  draw(viewProjection: mat4): void {
    if (!this.laid) this.lay();
    this.layer.draw(viewProjection, this.shown.faint ? faintly : 1);
  }

  dispose(): void {
    this.layer.dispose();
  }

  // Lays one around each thing chosen, of the kinds that show.
  private lay(): void {
    const { shown } = this;
    const circles = shown.chosen.flatMap((number): Circle[] => {
      const thing = shown.things.get(number);
      if (!thing || !shown.layers.kinds.has(thing.kind)) return [];
      // A type's own size needs no model.
      const reach = thing.circle > 0 ? null : this.farthest(thing);
      return [{ x: thing.x, y: thing.y, across: acrossOf(thing, reach) }];
    });
    void this.classic?.bring();
    this.layer.lay(circles, (x, y) => heightAt(shown, x, y));
    this.laid = true;
  }

  // How far a thing's own model or Classic's reaches, whichever is larger; null while neither is known.
  private farthest(thing: PlacedThing): number | null {
    const own = this.reachOf(thing);
    const classic = this.classic?.of(thing) ?? null;
    return own === null || classic === null ? (own ?? classic) : Math.max(own, classic);
  }
}
