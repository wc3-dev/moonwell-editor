/**
 * Draws models: each batch's copies in one instanced draw a layer of a geoset (modelPass.ts), those that the view sees
 * (sight.ts). What is solid comes first, a geoset's layers over one another; what blends goes over it after, a model's geosets
 * and particles in the game's order (turns.ts). What is solid casts the sun's shadows too (castPass.ts). A cliff's vertices
 * stand on the ground beneath them: each is raised by the height (without cliff levels) blended from the four corners of the
 * tile it falls in, as the ground is, so the model meets the ground beside it without a gap, and lit without a seam to it or
 * to the next cliff (cliffNormals.ts). Models load in the background, nearest the camera first; a model that is missing,
 * cannot be read or draws nothing is told to `failed`, and its things become markers. Each layer of models is lit by the
 * light it is given: the cliffs by the tileset's terrain light, the things by its unit light.
 *
 * Reforged and Definitive Edition have the fires, clouds and glows of many models as effects of another program, and not all
 * of them are known (model/effects.ts). A model that is nothing but such an unknown one there is drawn as Classic has it, whose
 * effects are the game's own particles, but fainter.
 */
import { mat3, type mat4 } from "gl-matrix";
import type { GraphicsMode } from "../../bridge/index.ts";
import { mapPaths, texturePaths } from "../model/files.ts";
import { blends, type LayerTexture, teamColorId, teamGlowId } from "../model/layers.ts";
import type { MapLayer, ModelLink } from "../model/model.ts";
import type { Terrain } from "../terrain.ts";
import { type Batch, linkedBatch } from "./batches.ts";
import { type Casting, CastPass } from "./castPass.ts";
import { cliffNormals, hardEdged } from "./cliffNormals.ts";
import { copiesTexture, type Room } from "./copies.ts";
import { modelReach, radiiOf, reliefReach } from "./culling.ts";
import type { Lighting } from "./lighting.ts";
import { bitsOf, type Drawn, type DrawnLayer, ModelPass, textureAt } from "./modelPass.ts";
import { normalsAcross } from "./modelShader.ts";
import { ModelStore, type StoredModel } from "./modelStore.ts";
import { type DrawnEmitter, ParticlePass } from "./particles.ts";
import type { Standing } from "./posed.ts";
import { floatTexture, plainTexture } from "./program.ts";
import { Sight } from "./sight.ts";
import { inTurn, nearest, type Turn } from "./turns.ts";

/** The picture of the glow in the team's colour, player 1's; every player's has its shape. */
const glowPath = "ReplaceableTextures\\TeamGlow\\TeamGlow00.blp";

/** A geoset or an emitter that blends, by what says when its turn comes. */
type Blending = Turn & { drawn: Drawn | DrawnEmitter };

/**
 * A batch on the card: its geosets and emitters, those geosets that are solid, and what blends of both; its model, and how far
 * each of its copies reaches from its place.
 */
type Loaded = {
  batch: Batch;
  stored: StoredModel;
  /** What its copies are (copies.ts). */
  copies: WebGLTexture;
  geosets: Drawn[];
  emitters: DrawnEmitter[];
  solid: Drawn[];
  blending: Blending[];
  radii: Float32Array;
  /** What blends in the order it is drawn, and the number of the camera's view it was put in that order for. */
  turns: { order: readonly Blending[]; view: number };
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
  const { batch, stored, copies } = loaded;
  const strength = batch.classic && !picking ? borrowed : 1;
  return { stored, copies, room, cliff: batch.cliff, strength };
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
  /** Whether it lights as HD and Definitive Edition do, in linear colour. */
  private readonly pbr: boolean;
  private readonly pass: ModelPass;
  private readonly store: ModelStore;
  /** The ground's heights without cliff levels, which cliffs stand on, and the greatest of them either way. */
  private readonly relief: { texture: WebGLTexture; reach: number };
  /** What a layer shows whose texture is missing: white in Classic, black in the others (seen in 3.0.1). */
  private readonly missing: WebGLTexture;
  /** The batches it draws, and those whose models have been asked for. */
  private readonly batches = new Set<Batch>();
  private readonly asked = new Set<Batch>();
  /** What the camera sees of them, and in HD and Definitive Edition, where they cast shadows, the sun, with what draws those. */
  private readonly eye: Sight;
  private readonly sun: { sight: Sight; pass: CastPass } | null;
  private readonly loaded: Loaded[] = [];
  /** What draws the particles, made when the first model that gives off any has loaded. */
  private particles: ParticlePass | null = null;
  /** The clock the animations play by, in seconds; the renderer sets it before each frame. */
  time = 0;
  /** The camera's axes, toward the eye, right and up, by which what faces it turns; set as the clock is. */
  camera = mat3.create();
  private stopped = false;

  constructor(
    private readonly gl: WebGL2RenderingContext,
    private readonly terrain: Terrain,
    url: (path: string, classic?: boolean) => string,
    private readonly changed: () => void,
    private readonly failed: (batch: Batch) => void,
    mode: GraphicsMode,
  ) {
    this.pbr = mode !== "sd";
    this.pass = new ModelPass(gl);
    this.store = new ModelStore(gl, url, mode);
    this.eye = new Sight(gl);
    this.sun = this.pbr ? { sight: new Sight(gl), pass: new CastPass(gl) } : null;
    this.relief = {
      texture: floatTexture(gl, terrain.columns, terrain.rows, terrain.relief),
      reach: reliefReach(terrain.relief),
    };
    this.missing = plainTexture(gl, this.pbr ? [0, 0, 0, 255] : [255, 255, 255, 255]);
  }

  // Lights the loaded cliffs without seams.
  private join(): void {
    const { gl } = this;
    const cliffs = this.loaded.filter(({ batch }) => batch.cliff);
    if (cliffs.length === 0) return;
    const joined = cliffNormals(
      cliffs.map(({ batch, geosets }) => ({
        ...batch,
        hard: this.pbr && hardEdged(batch.model),
        geosets,
      })),
      this.terrain,
    );
    cliffs.forEach(({ geosets }, index) => {
      geosets.forEach((geoset, k) => {
        const normals = joined[index]?.[k] ?? new Float32Array();
        const down = Math.max(Math.ceil(normals.length / 3 / normalsAcross), 1);
        const texels = new Float32Array(normalsAcross * down * 3);
        texels.set(normals);
        if (geoset.joined) gl.deleteTexture(geoset.joined);
        geoset.joined = floatTexture(gl, normalsAcross, down, texels, 3);
      });
    });
  }

  private clearLoaded(): void {
    const { gl } = this;
    for (const { copies, geosets } of this.loaded) {
      gl.deleteTexture(copies);
      for (const { joined } of geosets) gl.deleteTexture(joined);
    }
    this.loaded.length = 0;
  }

  /** Draws `batches` in place of those it drew, once `load` has run. The models and textures it has loaded stay. */
  replace(batches: readonly Batch[]): void {
    this.clearLoaded();
    this.eye.clear();
    this.sun?.sight.clear();
    this.batches.clear();
    this.asked.clear();
    for (const batch of batches) this.batches.add(batch);
  }

  /** Whether any loaded model of the batches `shown` plays an animation or gives off particles, so the view must be drawn again each frame. */
  moves(shown: (batch: Batch) => boolean): boolean {
    return this.loaded.some(
      ({ batch, stored, emitters }) =>
        shown(batch) && (stored.model.animation.frames > 1 || emitters.length > 0),
    );
  }

  /** Loads the models of the batches not loaded yet, those nearest `near` first, a few at a time. */
  async load(near: [number, number]): Promise<void> {
    const distance = (batch: Batch) =>
      Math.hypot((batch.instances[12] ?? 0) - near[0], (batch.instances[13] ?? 0) - near[1]);
    const queue = [...this.batches]
      .filter((batch) => !this.asked.has(batch))
      .sort((a, b) => distance(a) - distance(b));
    for (const batch of queue) this.asked.add(batch);
    const worker = async () => {
      for (let batch = queue.shift(); batch; batch = queue.shift()) {
        if (this.stopped) return;
        await this.loadBatch(batch);
      }
    };
    await Promise.all(Array.from({ length: 6 }, worker));
    if (this.stopped) return;
    // What blends goes over one another in the same order whichever came first.
    const place = new Map([...this.batches].map((batch, index) => [batch, index]));
    this.loaded.sort((a, b) => (place.get(a.batch) ?? 0) - (place.get(b.batch) ?? 0));
    this.join();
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
    const { gl, pass, particles } = this;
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
            if (!begun.particles) particles?.begin(frame);
            begun.particles = true;
            if (used !== stored) {
              faces(false);
              particles?.use(standingOf(each, picking));
            }
            used = stored;
            particles?.draw(drawn, each.room.count);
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
    if (!this.sun) return;
    const { gl, time } = this;
    const { sight, pass } = this.sun;
    const seen = this.see(sight, viewProjection, shown);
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
    const { camera, time, terrain, relief } = this;
    return { viewProjection, camera, time, terrain, relief: relief.texture };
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
    const { gl } = this;
    this.stopped = true;
    this.clearLoaded();
    this.eye.clear();
    this.sun?.sight.clear();
    this.sun?.pass.dispose();
    this.particles?.dispose();
    this.pass.dispose();
    this.store.dispose();
    gl.deleteTexture(this.relief.texture);
    gl.deleteTexture(this.missing);
  }

  // Puts a batch on the card, with the models its own brings along; one that shows nothing at all is told to `failed`.
  private async loadBatch(batch: Batch): Promise<void> {
    const own = await this.put(batch);
    const brought = await Promise.all(
      own.links.map((link) => {
        const linked = linkedBatch(batch, link);
        this.batches.add(linked);
        this.asked.add(linked);
        return this.put(linked);
      }),
    );
    if ([own, ...brought].some((each) => each.shows)) return;
    if (this.stopped || !this.batches.has(batch)) return;
    if (own.effects && !batch.classic) {
      const classic = { ...batch, key: `${batch.key}|classic`, classic: true };
      this.batches.add(classic);
      this.asked.add(classic);
      await this.loadBatch(classic);
      return;
    }
    this.failed(batch);
  }

  // Loads a batch's model and what it draws of it. A batch replaced while it loaded is dropped.
  private async put(batch: Batch): Promise<Put> {
    const stored = await this.store.model(batch.model, batch.pose, batch.classic);
    if (!stored || this.stopped || !this.batches.has(batch)) return nothing;
    const { geosets: shapes, links, emitters, effects } = stored.model;
    if (shapes.length === 0 && emitters.length === 0) return { shows: false, links, effects };
    const [layers, pictures] = await Promise.all([
      Promise.all(
        shapes.map(({ layers, tangents }) =>
          Promise.all(layers.map((layer) => this.loadLayer(layer, batch, tangents !== null))),
        ),
      ),
      Promise.all(emitters.map(({ texture }) => this.image(texture, batch, false))),
    ]);
    if (this.stopped || !this.batches.has(batch)) return nothing;
    this.eye.give(batch);
    this.sun?.sight.give(batch);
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
    if (giving.length > 0) this.particles ??= new ParticlePass(this.gl);
    const positions = shapes.map((geoset) => geoset.positions);
    // A cliff stands on the ground's relief, which its copy's place leaves out.
    const reach =
      modelReach(positions, stored.model.animation) + (batch.cliff ? this.relief.reach : 0);
    const blending = [
      ...geosets
        .filter(({ geoset }) => !geoset.solid)
        .map((drawn) => ({ ...turnOf(drawn.geoset), drawn })),
      // An effect that shines over its thing does so over all of it.
      ...giving.map((drawn) => {
        return { ...turnOf(drawn.emitter, (drawn.emitter.effect?.over ?? 0) > 0), drawn };
      }),
    ];
    this.loaded.push({
      batch,
      stored,
      copies: copiesTexture(this.gl, batch),
      geosets,
      emitters: giving,
      solid: geosets.filter(({ geoset }) => geoset.solid),
      blending,
      radii: radiiOf(
        batch.instances,
        batch.count,
        Math.max(reach, ...emitters.map((emitter) => emitter.reach)),
      ),
      turns: { order: blending, view: -1 },
    });
    this.changed();
    const seen = geosets.some((geoset) =>
      geoset.layers.some(({ layer, texture }) => !layer.blend || !this.store.isClear(texture)),
    );
    return { shows: seen || giving.length > 0, links, effects };
  }

  // The picture a layer or an emitter names, or what stands in for it.
  private async image(texture: LayerTexture, batch: Batch, hd: boolean): Promise<WebGLTexture> {
    if (texture.name === teamColorId) return this.missing;
    const paths = texture.name === teamGlowId ? [glowPath] : texturePaths(texture.name, batch, hd);
    return (await this.store.texture(paths, texture, this.pbr)) ?? this.missing;
  }

  private async loadLayer(layer: MapLayer, batch: Batch, tangents: boolean): Promise<DrawnLayer> {
    const { hd } = layer;
    const image = (texture: LayerTexture) => this.image(texture, batch, hd !== null);
    const map = (texture: LayerTexture | null | undefined, paths: string[], srgb = false) =>
      this.store.texture(paths, texture ?? layer.texture, srgb);
    const glowing = typeof hd?.emissive?.name === "string" ? [hd.emissive.name] : [];
    const [texture, orm, normalMap, emissive, ...pages] = await Promise.all([
      image(layer.texture),
      map(hd?.orm, mapPaths(layer, batch, "orm")),
      // The normal map counts only with the tangents to turn it by.
      map(hd?.normal, tangents ? mapPaths(layer, batch, "normal") : []),
      map(hd?.emissive, glowing, this.pbr),
      ...[...(layer.pages?.values() ?? [])].map(
        async (page): Promise<[LayerTexture, WebGLTexture]> => [page, await image(page)],
      ),
    ]);
    const maps = { orm, normalMap, emissive };
    const shows = layer.pages ? new Map(pages) : null;
    return { layer, texture, pages: shows, ...maps, bits: bitsOf(layer, maps, this.pbr) };
  }
}
