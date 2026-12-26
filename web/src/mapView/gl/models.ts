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
import { mapPaths, texturePaths } from "../model/files.ts";
import { blends, type LayerTexture, teamColorId, teamGlowId } from "../model/layers.ts";
import type { MapLayer, ModelLink } from "../model/model.ts";
import { type Batch, classicBatch, linkedBatch } from "./batches.ts";
import type { Casting } from "./castPass.ts";
import { cliffNormals, hardEdged } from "./cliffNormals.ts";
import { CopySheet, type Room } from "./copies.ts";
import { modelReach, radiiOf } from "./culling.ts";
import type { Land } from "./land.ts";
import type { Lighting } from "./lighting.ts";
import type { ModelKit } from "./modelKit.ts";
import { bitsOf, type Drawn, type DrawnLayer, textureAt } from "./modelPass.ts";
import type { StoredModel } from "./modelStore.ts";
import type { DrawnEmitter } from "./particles.ts";
import type { Standing } from "./posed.ts";
import { around, changedCorners, copiesNear, cornersOf, SeamlessNormals } from "./seams.ts";
import { Sight } from "./sight.ts";
import { inTurn, nearest, type Turn } from "./turns.ts";

/** The picture of the glow in the team's colour, player 1's; every player's has its shape. */
const glowPath = "ReplaceableTextures\\TeamGlow\\TeamGlow00.blp";

/** A geoset or an emitter that blends, by what says when its turn comes. */
type Blending = Turn & { drawn: Drawn | DrawnEmitter };

/** How a batch on the card comes from the one its layer was given: it is that, or one its model brings along, or Classic's. */
type From = (given: Batch) => Batch;

/** A batch on the card: its model and what of that is drawn, and its copies, which an edit changes. */
type Loaded = {
  from: From;
  /** Its place among what comes of the one given. */
  place: number;
  batch: Batch;
  stored: StoredModel;
  geosets: Drawn[];
  emitters: DrawnEmitter[];
  /** Those of the geosets that are solid, and what blends of both. */
  solid: Drawn[];
  blending: Blending[];
  /** How far the model reaches from its place. */
  reach: number;
  /** What its copies are, and how far each of them reaches. */
  sheet: CopySheet;
  radii: Float32Array;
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
 * particles only of what is nothing else.
 */
export type Part = "solid" | "shape" | "blended" | "numbers";

/** How strong what is drawn as Classic has it is in the other modes: at this, those of the game come closest to it. */
const borrowed = 0.12;

// The copies of a batch that are seen, and how they are drawn: at full strength to be picked, so that what is faint can be.
const standingOf = ({ loaded, room }: Seen, picking = false): Standing => {
  const { batch, stored, sheet } = loaded;
  const strength = batch.classic && !picking ? borrowed : 1;
  return { stored, copies: sheet.texture, room, cliff: batch.cliff, strength };
};

const turnOf = ({ priority, middle }: Turn, last = false): Turn => ({ priority, middle, last });

// What a pass draws of a batch for a part, what blends in its order.
function partsOf(
  { geosets, emitters, solid, turns }: Loaded,
  part: Part,
): readonly (Drawn | DrawnEmitter)[] {
  if (part === "blended") return turns.order.map(({ drawn }) => drawn);
  if (part === "numbers") return geosets.length > 0 ? geosets : emitters;
  return solid;
}

// How a solid geoset casts its shadow: by its first layer; null for none, where that leaves no depth.
function castingOf({ layers: [first] }: Drawn): Casting | null {
  if (!first || first.layer.noDepth) return null;
  return first.layer.blend === blends.key ? "cut" : "whole";
}

// The layers a pass draws of a geoset for a part.
function layersOf({ layers, body }: Drawn, part: Part): readonly (DrawnLayer | undefined)[] {
  if (part === "numbers") return [body];
  return part === "shape" ? layers.slice(0, 1) : layers;
}

/** What became of a batch put on the card: whether it shows anything, and what its model has besides. */
type Put = { shows: boolean; links: ModelLink[]; effects: boolean };
const nothing: Put = { shows: false, links: [], effects: false };

export class ModelLayer {
  /** The batches it draws by their keys, in the order what blends of them goes over one another. */
  private given = new Map<string, Given>();
  private loaded: Loaded[] = [];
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
      ? Math.max(...loaded.map(({ stored }) => groundReach(stored.model)))
      : null;
  }

  /** The middle of the body of a batch's model, by the batch's key; null for none, and until it has loaded. */
  middleOf(key: string): Point | null {
    const [own] = this.given.get(key)?.loaded ?? [];
    return own ? bodyMiddle(own.stored.model) : null;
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
    this.list();
  }

  /** Has the cliffs stand on the ground as it is now, which has changed there. */
  level(area: CornerArea): void {
    this.unlit = around(this.unlit, area);
    for (const loaded of this.loaded) {
      const { batch, reach } = loaded;
      if (!batch.cliff) continue;
      loaded.radii = this.radiiOf(batch, reach);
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
      loaded.sheet.take(now);
      Object.assign(loaded, this.standing(loaded, now));
    }
  }

  // What goes by where a batch's copies stand, which the views look through from now on.
  private standing(
    { reach, blending }: Pick<Loaded, "reach" | "blending">,
    batch: Batch,
  ): Pick<Loaded, "batch" | "radii" | "turns"> {
    this.eye.give(batch);
    this.sun?.give(batch);
    return {
      batch,
      radii: this.radiiOf(batch, reach),
      turns: { order: blending, view: -1 },
    };
  }

  // How far a batch's copies reach. A cliff stands on the ground's relief, which its copy's place leaves out.
  private radiiOf({ instances, count, cliff }: Batch, reach: number): Float32Array {
    return radiiOf(instances, count, reach + (cliff ? this.land.reach : 0));
  }

  private forget(batch: Batch): void {
    this.eye.drop(batch);
    this.sun?.drop(batch);
  }

  private drop({ batch, sheet, geosets }: Loaded): void {
    this.forget(batch);
    this.unlit = around(this.unlit, cornersOf(batch.pieces));
    sheet.dispose();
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

  /** Whether any loaded model of the batches `shown` plays an animation or gives off particles, so the view must be drawn again each frame. */
  moves(shown: (batch: Batch) => boolean): boolean {
    return this.loaded.some(
      ({ batch, stored, emitters }) =>
        shown(batch) && (stored.model.animation.frames > 1 || emitters.length > 0),
    );
  }

  /** Loads the models of the batches not loaded yet, those nearest `near` first, a few at a time. */
  async load(near: readonly [x: number, y: number]): Promise<void> {
    const distance = ({ batch: { instances } }: Given) =>
      Math.hypot((instances[12] ?? 0) - near[0], (instances[13] ?? 0) - near[1]);
    const queue = [...this.given.values()]
      .filter(({ asked }) => !asked)
      .sort((a, b) => distance(a) - distance(b));
    for (const given of queue) given.asked = true;
    this.loads++;
    const worker = async () => {
      for (let given = queue.shift(); given && !this.stopped; given = queue.shift()) {
        if (this.has(given)) await this.bring(given, (batch) => batch, 0);
      }
    };
    await Promise.all(Array.from({ length: 6 }, worker));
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
   */
  draw(
    viewProjection: mat4,
    light: Lighting,
    parts: readonly Part[],
    shown: (batch: Batch) => boolean = () => true,
    faces: (on: boolean) => void = () => {},
  ): void {
    const { gl, kit } = this;
    const pass = kit.geosets;
    if (this.unlit && this.whole) {
      this.join(this.unlit);
      this.unlit = null;
    }
    const picking = parts.includes("numbers");
    const frame = { ...this.frame(viewProjection), light, picking, faces };
    const seen = this.see(this.eye, viewProjection, shown);
    for (const each of seen) this.order(each, light.eye);
    // What the program in hand goes by: a batch for its geosets, its model for its particles.
    let used: Loaded | StoredModel | null = null;
    const begun = { geosets: false, particles: false };
    for (const part of parts) {
      for (const each of seen) {
        const { loaded } = each;
        const { stored } = loaded;
        for (const drawn of partsOf(loaded, part)) {
          if ("emitter" in drawn) {
            if (!begun.particles) kit.particles.begin(frame);
            begun.particles = true;
            if (used !== stored) {
              faces(false);
              kit.particles.use(standingOf(each, picking));
            }
            used = stored;
            kit.particles.draw(drawn, each.room.count);
          } else {
            if (!begun.geosets) pass.begin(frame);
            begun.geosets = true;
            if (used !== loaded) pass.use(standingOf(each, picking));
            used = loaded;
            const whole = part === "numbers" || (part !== "blended" && drawn.geoset.solid);
            pass.draw(drawn, layersOf(drawn, part), whole);
          }
        }
      }
    }
    gl.depthMask(true);
    gl.disable(gl.BLEND);
    gl.disable(gl.CULL_FACE);
    gl.bindVertexArray(null);
  }

  /** Draws how far what is solid of the batches `shown` is from the sun, whose view this is; nothing in Classic. */
  cast(viewProjection: mat4, shown: (batch: Batch) => boolean = () => true): void {
    const { gl, time, sun } = this;
    if (!sun) return;
    const pass = this.kit.cast;
    const seen = this.see(sun, viewProjection, shown);
    for (const casting of ["whole", "cut"] as const) {
      pass.begin(casting, this.frame(viewProjection));
      for (const each of seen) {
        const { solid, stored } = each.loaded;
        const casts = solid.filter((drawn) => castingOf(drawn) === casting);
        if (casts.length > 0) pass.use(standingOf(each));
        for (const drawn of casts) {
          const [first] = drawn.layers;
          if (first) pass.draw(drawn, first.layer, textureAt(first, stored, time));
        }
      }
    }
    gl.disable(gl.CULL_FACE);
    gl.bindVertexArray(null);
  }

  // How the copies stand in a frame.
  private frame(viewProjection: mat4) {
    const { camera, time, land } = this;
    const { terrain, textures } = land;
    return { viewProjection, camera, time, terrain, relief: textures.relief };
  }

  // The batches `shown` of which this view sees a copy, with those copies on the card.
  private see(sight: Sight, viewProjection: mat4, shown: (batch: Batch) => boolean): Seen[] {
    sight.turn(viewProjection);
    const found = this.loaded.flatMap((loaded): Seen[] => {
      if (!shown(loaded.batch)) return [];
      const room = sight.see(loaded.batch, loaded.radii);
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
    this.eye.clear();
    this.sun?.clear();
  }

  // Puts on the card what comes of a batch, with the models its own brings along; one that shows nothing at all is `bare`.
  private async bring(given: Given, from: From, place: number): Promise<void> {
    const own = await this.put(given, from, place);
    const brought = await Promise.all(
      own.links.map((link, index) =>
        this.put(given, (batch) => linkedBatch(from(batch), link), place + 1 + index),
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
  private async put(given: Given, from: From, place: number): Promise<Put> {
    const { store } = this.kit;
    const asked = from(given.batch);
    const stored = await store.model(asked.model, asked.pose, asked.classic);
    if (!stored || !this.has(given)) return nothing;
    const { geosets: shapes, links, emitters, effects } = stored.model;
    if (shapes.length === 0 && emitters.length === 0) return { shows: false, links, effects };
    const [layers, pictures] = await Promise.all([
      Promise.all(
        shapes.map(({ layers, tangents }) =>
          Promise.all(layers.map((layer) => this.loadLayer(layer, asked, tangents !== null))),
        ),
      ),
      Promise.all(emitters.map(({ texture }) => this.image(texture, asked, false))),
    ]);
    if (!this.has(given)) return nothing;
    const geosets = shapes.flatMap((geoset, index): Drawn[] => {
      const buffers = stored.buffers[index];
      const drawn = layers[index] ?? [];
      if (!buffers) return [];
      return [
        {
          ...buffers,
          geoset,
          layers: drawn,
          body: drawn.find(({ layer }) => layer.blend <= blends.blend) ?? drawn[0],
          positions: geoset.positions,
          normals: geoset.normals,
          joined: null,
        },
      ];
    });
    const giving = emitters.flatMap((emitter, index): DrawnEmitter[] => {
      const buffers = stored.emitters[index];
      const picture = pictures[index];
      if (!buffers || !picture) return [];
      return [{ ...buffers, emitter, index, picture }];
    });
    const positions = shapes.map((geoset) => geoset.positions);
    const blending = [
      ...geosets
        .filter(({ geoset }) => !geoset.solid)
        .map((drawn) => ({ ...turnOf(drawn.geoset), drawn })),
      // An effect that shines over its thing does so over all of it.
      ...giving.map((drawn) => {
        return { ...turnOf(drawn.emitter, (drawn.emitter.effect?.over ?? 0) > 0), drawn };
      }),
    ];
    const reach = Math.max(
      modelReach(positions, stored.model.animation),
      ...emitters.map((emitter) => emitter.reach),
    );
    const batch = from(given.batch);
    this.unlit = around(this.unlit, cornersOf(batch.pieces));
    given.loaded.push({
      from,
      place,
      stored,
      geosets,
      emitters: giving,
      solid: geosets.filter(({ geoset }) => geoset.solid),
      blending,
      reach,
      sheet: new CopySheet(this.gl, batch),
      ...this.standing({ reach, blending }, batch),
    });
    // What blends goes over the rest in the same order whichever came first.
    given.loaded.sort((a, b) => a.place - b.place);
    this.list();
    this.changed();
    const seen = geosets.some((geoset) =>
      geoset.layers.some(({ layer, texture }) => !layer.blend || !store.isClear(texture)),
    );
    return { shows: seen || giving.length > 0, links, effects };
  }

  // The picture a layer or an emitter names, or what stands in for it.
  private async image(texture: LayerTexture, batch: Batch, hd: boolean): Promise<WebGLTexture> {
    const { store, missing, pbr } = this.kit;
    if (texture.name === teamColorId) return missing;
    const paths = texture.name === teamGlowId ? [glowPath] : texturePaths(texture.name, batch, hd);
    return (await store.texture(paths, texture, pbr)) ?? missing;
  }

  private async loadLayer(layer: MapLayer, batch: Batch, tangents: boolean): Promise<DrawnLayer> {
    const { store, pbr } = this.kit;
    const { hd } = layer;
    const image = (texture: LayerTexture) => this.image(texture, batch, hd !== null);
    const map = (texture: LayerTexture | null | undefined, paths: string[], srgb = false) =>
      store.texture(paths, texture ?? layer.texture, srgb);
    const glowing = typeof hd?.emissive?.name === "string" ? [hd.emissive.name] : [];
    const [texture, orm, normalMap, emissive, ...pages] = await Promise.all([
      image(layer.texture),
      map(hd?.orm, mapPaths(layer, batch, "orm")),
      // The normal map counts only with the tangents to turn it by.
      map(hd?.normal, tangents ? mapPaths(layer, batch, "normal") : []),
      map(hd?.emissive, glowing, pbr),
      ...[...(layer.pages?.values() ?? [])].map(
        async (page): Promise<[LayerTexture, WebGLTexture]> => [page, await image(page)],
      ),
    ]);
    const maps = { orm, normalMap, emissive };
    const shows = layer.pages ? new Map(pages) : null;
    return { layer, texture, pages: shows, ...maps, bits: bitsOf(layer, maps, pbr) };
  }
}
