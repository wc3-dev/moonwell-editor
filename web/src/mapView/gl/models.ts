/**
 * Draws models: each batch's copies in one instanced draw a layer of a geoset (modelPass.ts), those that the view sees
 * (sight.ts). What is solid comes first, a geoset's layers over one another; what blends goes over it after, a model's geosets
 * and particles in the game's order (turns.ts). What is solid casts the sun's shadows too (castPass.ts). A cliff's vertices
 * stand on the ground beneath them: each is raised by the height (without cliff levels) blended from the four corners of the
 * tile it falls in, as the ground is, so the model meets the ground beside it without a gap, and lit without a seam to it or
 * to the next cliff (cliffNormals.ts). Models load in the background, nearest the camera first; a model that is missing,
 * cannot be read or draws nothing leaves its batch `bare`. Each layer of models is lit by the light it is given: the cliffs by
 * the tileset's terrain light, the things by its unit light.
 *
 * An edit gives the layer other batches, and only what differs goes to the card: a batch that stays is left alone, one with the
 * same key has the copies written that are others, and only one with a new key is loaded. Of the cliffs, those near the edit are
 * lit anew (seams.ts).
 *
 * Reforged and Definitive Edition have the fires, clouds and glows of many models as effects of another program, and not all
 * of them are known (model/effects.ts). A model that is nothing but such an unknown one there is drawn as Classic has it, whose
 * effects are the game's own particles, but fainter.
 */
import { mat3, type mat4 } from "gl-matrix";
import type { CornerArea } from "../../bridge/index.ts";
import { bodyMiddle, groundReach, type Point } from "../model/bounds.ts";
import type { ModelLink } from "../model/model.ts";
import { type Cover, coverOf, finestAhead, type ViewScale } from "./ahead.ts";
import { type Batch, classicBatch, linkedBatch } from "./batches.ts";
import { cliffNormals, hardEdged } from "./cliffNormals.ts";
import { type CopyPlace, CopySheet, type Room } from "./copies.ts";
import { ballsOf, planesOf } from "./culling.ts";
import {
  type Blending,
  blendingOf,
  dressed,
  isMoving,
  pickedOf,
  type Reach,
  reachOf,
} from "./dressed.ts";
import type { Land } from "./land.ts";
import type { Lighting } from "./lighting.ts";
import type { ModelKit } from "./modelKit.ts";
import { type Drawn, type DrawnLayer, hasShape, type ModelFrame } from "./modelPass.ts";
import type { StoredModel } from "./modelStore.ts";
import type { DrawnEmitter } from "./particles.ts";
import type { Standing } from "./posed.ts";
import { around, changedCorners, copiesNear, cornersOf, SeamlessNormals } from "./seams.ts";
import { Sight } from "./sight.ts";
import { inTurn, nearest } from "./turns.ts";

/** How a batch on the card comes from the one its layer was given: it is that, or one its model brings along, or Classic's. */
type From = (given: Batch) => Batch;

/** A batch on the card: its model and what of that is drawn, and its copies, which an edit changes. */
type Loaded = {
  from: From;
  /** Its place among what comes of the one given. */
  place: number;
  /** Where its model stands in the one that brings it along; null for one by itself. */
  link: mat4 | null;
  batch: Batch;
  stored: StoredModel;
  geosets: Drawn[];
  emitters: DrawnEmitter[];
  /** Those of the geosets that are solid, and what blends of both. */
  solid: Drawn[];
  blending: Blending[];
  /** What says where its things are, for picking; nothing where nothing of it shows. */
  picked: readonly (Drawn | DrawnEmitter)[];
  /** Whether it is another from moment to moment. */
  moves: boolean;
  /** How far the model and its particles reach from its place. */
  reach: Reach;
  /** Those of the solid ones whose depth can be drawn ahead of them, and what a copy covers by them, which says whether to (ahead.ts). */
  shaped: Drawn[];
  cover: Cover;
  /** Where its copies are in the layer's sheet, and a ball around each of them (culling.ts). */
  copies: CopyPlace;
  balls: Float32Array;
  /** What blends in the order it is drawn, and the number of the camera's view it was put in that order for. */
  turns: { order: readonly Blending[]; view: number };
};

/** A batch the layer was given, and what has come of it. */
type Given = {
  batch: Batch;
  /** What is on the card of it: more than its own model, where that brings others along. */
  loaded: Loaded[];
  asked: boolean;
  /** Whether it is known that nothing of it shows. */
  bare: boolean;
};

/** A batch, and the room with those of its copies that a view sees. */
type Seen = { loaded: Loaded; room: Room };

/**
 * What to draw of the models: what is solid, all of its layers; only its first layers, which hide what is behind them; what
 * blends, with the particles, which goes over the rest; or all of them in the colours of their things' numbers, for picking,
 * particles only of what shows nothing else.
 */
export type Part = "solid" | "shape" | "blended" | "numbers";

/** How strong what is drawn as Classic has it is in the other modes: at this, those of the game come closest to it. */
const borrowed = 0.12;

// The copies of a batch that are seen, and how they are drawn: at full strength to be picked, so that what is faint can be.
const standingOf = ({ loaded, room }: Seen, picking = false): Standing => {
  const { batch, stored, copies } = loaded;
  const strength = batch.classic && !picking ? borrowed : 1;
  return { stored, first: copies.first, room, cliff: batch.cliff, strength };
};

// What a pass draws of a batch for a part, what blends in its order.
function partsOf({ solid, picked, turns }: Loaded, part: Part): readonly (Drawn | DrawnEmitter)[] {
  if (part === "blended") return turns.order.map(({ drawn }) => drawn);
  if (part === "numbers") return picked;
  return solid;
}

// The layers a pass draws of a geoset for a part.
function layersOf({ layers, body }: Drawn, part: Part): readonly (DrawnLayer | undefined)[] {
  if (part === "numbers") return [body];
  return part === "shape" ? layers.slice(0, 1) : layers;
}

/** What became of a batch put on the card: whether it shows anything, and what its model has besides. */
type Put = { shows: boolean; links: ModelLink[]; effects: boolean };
const nothing: Put = { shows: false, links: [], effects: false };

/** What draws the parts of a frame's batches, in whatever order: each program is begun, and told of a batch, only when it is another. */
class Hand {
  private readonly begun = { geosets: false, particles: false };
  /** The batch the program in use was made ready for, and whether that is the particles'. */
  private used: { loaded: Loaded | null; particles: boolean } = { loaded: null, particles: false };

  constructor(
    private readonly kit: ModelKit,
    private readonly frame: ModelFrame,
    private readonly finest: number,
  ) {}

  drawGeoset(seen: Seen, drawn: Drawn, part: Part): void {
    const { frame, begun } = this;
    const { geosets } = this.kit;
    if (!begun.geosets) geosets.begin(frame);
    begun.geosets = true;
    if (this.turnTo(seen, false)) geosets.use(standingOf(seen, frame.picking));
    const whole = part === "numbers" || (part !== "blended" && drawn.geoset.solid);
    const ahead = seen.loaded.cover.grain <= this.finest ? "drawn" : null;
    geosets.draw(drawn, layersOf(drawn, part), whole, ahead);
  }

  drawParticles(seen: Seen, drawn: DrawnEmitter): void {
    const { frame, begun } = this;
    const { particles } = this.kit;
    if (!begun.particles) particles.begin(frame);
    begun.particles = true;
    if (this.turnTo(seen, true)) {
      frame.faces(false);
      particles.use(standingOf(seen, frame.picking));
    }
    particles.draw(drawn, seen.room.count);
  }

  // Goes on to a batch's geosets or particles. False where it was at them already.
  private turnTo({ loaded }: Seen, particles: boolean): boolean {
    const { used } = this;
    if (used.loaded === loaded && used.particles === particles) return false;
    used.loaded = loaded;
    used.particles = particles;
    return true;
  }
}

export class ModelLayer {
  /** The batches it draws by their keys, in the order what blends of them goes over one another. */
  private given = new Map<string, Given>();
  private loaded: Loaded[] = [];
  /** What their copies are. */
  private readonly sheet: CopySheet;
  /** What the camera sees of them, and in HD and Definitive Edition, where they cast shadows, the sun. */
  private readonly eye: Sight;
  private readonly sun: Sight | null;
  /** Where the cliffs are to be lit anew before the next frame, once all it was first given has loaded; null for nowhere. */
  private unlit: CornerArea | null = null;
  private whole = false;
  /** How many calls of `load` are under way. */
  private loads = 0;
  /** The clock the animations play by, in seconds; the renderer sets it before each frame. */
  time = 0;
  /** The camera's axes, toward the eye, right and up, by which what faces it turns; set as the clock is. */
  camera = mat3.create();
  private stopped = false;

  /**
   * @param changed Is told when more of a model is there to draw.
   * @param failed Is told when another of `bare` is known.
   */
  constructor(
    private readonly gl: WebGL2RenderingContext,
    private readonly land: Pick<Land, "terrain" | "textures" | "falls" | "reach">,
    private readonly kit: ModelKit,
    private readonly changed: () => void,
    private readonly failed: () => void,
  ) {
    this.sheet = new CopySheet(gl);
    this.eye = new Sight(gl);
    this.sun = kit.pbr ? new Sight(gl) : null;
  }

  /** The batches it draws. */
  get batches(): Batch[] {
    return [...this.given.values()].map(({ batch }) => batch);
  }

  /** Those of which nothing shows: their model is missing, cannot be read or draws nothing. */
  get bare(): Batch[] {
    return [...this.given.values()].filter(({ bare }) => bare).map(({ batch }) => batch);
  }

  /** How far the model of a batch reaches over the ground from its place, by the batch's key; null until it has loaded. */
  groundReachOf(key: string): number | null {
    const loaded = this.given.get(key)?.loaded ?? [];
    return loaded.length > 0
      ? Math.max(...loaded.map(({ stored, link }) => groundReach(stored.model, link)))
      : null;
  }

  /**
   * The middle of the body of a batch's model, or of the first that it brings along where it has none itself, by the batch's key;
   * null for none, and until it has loaded.
   */
  middleOf(key: string): Point | null {
    for (const { stored, link } of this.given.get(key)?.loaded ?? []) {
      const middle = bodyMiddle(stored.model, link);
      if (middle) return middle;
    }
    return null;
  }

  /**
   * Draws `batches` in place of those it drew: at once those with a key that one had before, and the others once `load` has
   * run. The models and textures it has loaded stay.
   */
  replace(batches: readonly Batch[]): void {
    const before = this.given;
    this.given = new Map(
      batches.map((batch) => [
        batch.key,
        before.get(batch.key) ?? { batch, loaded: [], asked: false, bare: false },
      ]),
    );
    for (const batch of batches) {
      const given = this.given.get(batch.key);
      if (given && given.batch !== batch) this.renew(given, batch);
    }
    for (const [key, given] of before) {
      if (this.given.has(key)) continue;
      for (const loaded of given.loaded) this.drop(loaded);
    }
    this.sheet.reserve(batches.map(({ count }) => count));
    this.list();
  }

  /** Has the cliffs stand on the ground as it is now, which has changed there. */
  level(area: CornerArea): void {
    this.unlit = around(this.unlit, area);
    for (const loaded of this.loaded) {
      const { batch, reach } = loaded;
      if (!batch.cliff) continue;
      loaded.balls = this.ballsOf(batch, reach);
      this.eye.again(batch);
      this.sun?.again(batch);
    }
  }

  private renew(given: Given, batch: Batch): void {
    given.batch = batch;
    for (const loaded of given.loaded) {
      const now = loaded.from(batch);
      this.forget(loaded.batch);
      this.unlit = around(this.unlit, changedCorners(loaded.batch.pieces, now.pieces));
      loaded.copies = this.sheet.take(loaded.copies, now);
      Object.assign(loaded, this.standing(loaded, now));
    }
  }

  // What goes by where a batch's copies stand, which the views look through from now on.
  private standing(
    { reach, blending }: Pick<Loaded, "reach" | "blending">,
    batch: Batch,
  ): Pick<Loaded, "batch" | "balls" | "turns"> {
    this.eye.give(batch);
    this.sun?.give(batch);
    return {
      batch,
      balls: this.ballsOf(batch, reach),
      turns: { order: blending, view: -1 },
    };
  }

  // The balls around a batch's copies. A cliff stands on the ground's relief, which its copy's place leaves out.
  private ballsOf({ instances, count, cliff }: Batch, reach: Reach): Float32Array {
    const { model, particles } = reach;
    return ballsOf(instances, count, model + (cliff ? this.land.reach : 0), particles);
  }

  private forget(batch: Batch): void {
    this.eye.drop(batch);
    this.sun?.drop(batch);
  }

  private drop({ batch, copies, geosets }: Loaded): void {
    this.forget(batch);
    this.unlit = around(this.unlit, cornersOf(batch.pieces));
    this.sheet.giveBack(copies);
    for (const { joined } of geosets) joined?.dispose();
  }

  private list(): void {
    this.loaded = [...this.given.values()].flatMap(({ loaded }) => loaded);
  }

  // Lights the loaded cliffs near an area without seams.
  private join(area: CornerArea): void {
    const { terrain, falls } = this.land;
    const cliffs = this.loaded.flatMap(({ batch, geosets }) => {
      const { own, beside } = copiesNear(batch.pieces, area);
      const copies = [...own, ...beside];
      const hard = this.kit.pbr && hardEdged(batch.model);
      return copies.length > 0 ? [{ ...batch, own, copies, hard, geosets }] : [];
    });
    const joined = cliffNormals(cliffs, terrain, falls);
    cliffs.forEach(({ count, own, geosets }, index) => {
      if (own.length === 0) return;
      geosets.forEach((geoset, k) => {
        geoset.joined ??= new SeamlessNormals(this.gl, geoset.normals.length);
        geoset.joined.take(count, own, joined[index]?.[k] ?? new Float32Array());
      });
    });
  }

  /** Whether any loaded model of the batches `shown` is another from moment to moment, so the view must be drawn again each frame. */
  moves(shown: (batch: Batch) => boolean): boolean {
    return this.loaded.some(({ batch, moves }) => moves && shown(batch));
  }

  /** Loads the models of the batches not loaded yet, those nearest `near` first. */
  async load(near: readonly [x: number, y: number]): Promise<void> {
    const distance = ({ batch: { instances } }: Given) =>
      Math.hypot((instances[12] ?? 0) - near[0], (instances[13] ?? 0) - near[1]);
    const queue = [...this.given.values()]
      .filter(({ asked }) => !asked)
      .sort((a, b) => distance(a) - distance(b));
    for (const given of queue) given.asked = true;
    this.loads++;
    await Promise.all(queue.map((given) => this.bring(given, (batch) => batch, 0)));
    this.loads--;
    if (this.whole || this.stopped || this.loads > 0) return;
    this.whole = true;
    if (this.unlit) this.changed();
  }

  // Whether it still draws a batch: one replaced by another with its key is the same here.
  private has(given: Given): boolean {
    return !this.stopped && this.given.get(given.batch.key) === given;
  }

  /**
   * Draws the copies of the batches `shown`: the parts asked for, one after the other.
   * @param faces Is told what comes next: something solid, whose ways of facing count, or not.
   * @param finest What `shape` gave in this frame, if it has drawn the same batches from here.
   */
  draw(
    viewProjection: mat4,
    light: Lighting,
    parts: readonly Part[],
    shown: (batch: Batch) => boolean = () => true,
    faces: (on: boolean) => void = () => {},
    finest = 0,
  ): void {
    const { gl, kit } = this;
    if (this.unlit && this.whole) {
      this.join(this.unlit);
      this.unlit = null;
    }
    const picking = parts.includes("numbers");
    const frame = { ...this.frame(viewProjection), light, picking, faces };
    const seen = this.see(this.eye, planesOf(viewProjection), shown);
    // What is picked needs no order, and may be given no eye.
    if (!picking) for (const each of seen) this.order(each, light.eye);
    const hand = new Hand(kit, frame, finest);
    for (const part of parts) {
      for (const each of seen) {
        for (const drawn of partsOf(each.loaded, part)) {
          if ("emitter" in drawn) hand.drawParticles(each, drawn);
          else hand.drawGeoset(each, drawn, part);
        }
      }
    }
    gl.depthMask(true);
    gl.disable(gl.BLEND);
    gl.disable(gl.CULL_FACE);
    gl.bindVertexArray(null);
  }

  /**
   * Draws how far what is solid of the batches `shown` is from the sun, whose view this is; nothing in Classic.
   * @param sides The planes that bound what casts a shadow that shows.
   */
  cast(viewProjection: mat4, sides: Float32Array, shown: (batch: Batch) => boolean): void {
    const { gl, sun } = this;
    if (!sun) return;
    const pass = this.kit.cast;
    const seen = this.see(sun, sides, shown);
    pass.begin(this.frame(viewProjection));
    for (const each of seen) {
      const standing = standingOf(each);
      for (const drawn of each.loaded.solid) pass.add(standing, drawn);
    }
    pass.draw();
    gl.disable(gl.CULL_FACE);
    gl.bindVertexArray(null);
  }

  /**
   * Draws how far the nearest of what is solid of the batches `shown` is, and nothing else of it, where that saves the card work in `draw`
   * (ahead.ts) and nothing has been drawn yet. Gives how fine the finest of those models are, for `draw`; none is as fine as 0.
   */
  shape(
    viewProjection: mat4,
    light: Lighting,
    shown: (batch: Batch) => boolean,
    scale: ViewScale,
  ): number {
    const { gl, kit } = this;
    const { shape, trial, geosets } = kit;
    const { result } = trial;
    if (result === "other" || result === "open") return 0;
    const seen = this.see(this.eye, planesOf(viewProjection), shown);
    const finest = finestAhead(seen, scale);
    if (finest === 0) return 0;
    const frame = this.frame(viewProjection);
    const ahead = seen.filter(({ loaded }) => loaded.cover.grain <= finest);
    gl.colorMask(false, false, false, false);
    shape.begin(frame);
    for (const each of ahead) {
      const standing = standingOf(each);
      for (const drawn of each.loaded.shaped) shape.add(standing, drawn);
    }
    shape.draw();
    if (result === "untried") {
      trial.by(() => {
        geosets.begin({ ...frame, light, picking: false, faces: () => {} });
        for (const each of ahead) {
          geosets.use(standingOf(each));
          for (const drawn of each.loaded.shaped)
            geosets.draw(drawn, drawn.layers.slice(0, 1), true, "tried");
        }
      });
      gl.depthMask(true);
      gl.clear(gl.DEPTH_BUFFER_BIT);
    }
    gl.colorMask(true, true, true, true);
    gl.disable(gl.CULL_FACE);
    gl.bindVertexArray(null);
    return result === "same" ? finest : 0;
  }

  // How the copies stand in a frame, with all that is new of them on the card.
  private frame(viewProjection: mat4) {
    const { camera, time, land, kit, sheet } = this;
    const { terrain, textures } = land;
    const frames = kit.store.send();
    sheet.send();
    const { relief } = textures;
    return { viewProjection, camera, time, terrain, relief, frames, sheet: sheet.texture };
  }

  // The batches `shown` of which this view sees a copy, with those copies on the card.
  private see(sight: Sight, sides: Float32Array, shown: (batch: Batch) => boolean): Seen[] {
    sight.turn(sides);
    const found = this.loaded.flatMap((loaded): Seen[] => {
      if (!shown(loaded.batch)) return [];
      const room = sight.see(loaded.batch, loaded.balls);
      return room && room.count > 0 ? [{ loaded, room }] : [];
    });
    sight.send();
    return found;
  }

  // Puts what blends of a batch in the order it is drawn, seen from `eye`.
  private order({ loaded, room }: Seen, eye: ArrayLike<number>): void {
    if (loaded.turns.view === this.eye.view || loaded.blending.length === 0) return;
    const copy = nearest(loaded.batch.instances, room.kept, room.count, eye);
    const order = inTurn(loaded.blending, copy, eye);
    loaded.turns = { order, view: this.eye.view };
  }

  dispose(): void {
    this.stopped = true;
    for (const loaded of this.loaded) this.drop(loaded);
    this.sheet.dispose();
    this.eye.clear();
    this.sun?.clear();
  }

  // Puts on the card what comes of a batch, with the models its own brings along; one that shows nothing at all is `bare`.
  private async bring(given: Given, from: From, place: number): Promise<void> {
    const own = await this.put(given, from, place);
    const brought = await Promise.all(
      own.links.map((link, index) =>
        this.put(given, (batch) => linkedBatch(from(batch), link), place + 1 + index, link.matrix),
      ),
    );
    if (!this.has(given) || [own, ...brought].some((each) => each.shows)) return;
    if (own.effects && !from(given.batch).classic) {
      const next = place + 1 + own.links.length;
      await this.bring(given, (batch) => classicBatch(from(batch)), next);
      return;
    }
    given.bare = true;
    this.failed();
  }

  // Loads a batch's model and what it draws of it, for the copies it has by then. A batch that has gone meanwhile is dropped.
  private async put(
    given: Given,
    from: From,
    place: number,
    link: mat4 | null = null,
  ): Promise<Put> {
    const { kit } = this;
    const asked = from(given.batch);
    const stored = await kit.store.model(asked.model, asked.pose, asked.classic);
    if (!stored || !this.has(given)) return nothing;
    const { geosets, emitters, links, effects } = stored.model;
    if (geosets.length === 0 && emitters.length === 0) return { shows: false, links, effects };
    const drawn = await dressed(kit, stored, asked);
    if (!this.has(given)) return nothing;
    const batch = from(given.batch);
    const blending = blendingOf(drawn);
    const picked = pickedOf(drawn);
    const reach = reachOf(stored.model);
    const solid = drawn.geosets.filter(({ geoset }) => geoset.solid);
    const shaped = solid.filter(hasShape);
    this.unlit = around(this.unlit, cornersOf(batch.pieces));
    given.loaded.push({
      from,
      place,
      link,
      stored,
      ...drawn,
      solid,
      blending,
      picked,
      moves: isMoving(stored.model, drawn),
      reach,
      shaped,
      cover: coverOf(shaped, reach.model),
      copies: this.sheet.give(batch),
      ...this.standing({ reach, blending }, batch),
    });
    // What blends goes over the rest in the same order whichever came first.
    given.loaded.sort((a, b) => a.place - b.place);
    this.list();
    this.changed();
    return { shows: picked.length > 0, links, effects };
  }
}
