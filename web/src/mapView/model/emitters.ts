/**
 * A model's particle emitters as the view draws them. Nothing is kept of a particle: the graphics card works each one out
 * from when it was born and a number made from its emitter and its turn (gl/particles.ts). What is here says when in a
 * round particles are born, and how the emitter stands and what it gives them at each of its model's frames.
 */
import { mat4 } from "gl-matrix";
import { rowOf } from "../matrix.ts";
import { type Animation, type Loop, momentIn } from "./animation.ts";
import { blends, type LayerTexture, type ParsedTexture, textureAt } from "./layers.ts";
import { type ModelNode, type Nodes, type Pose, posesAt } from "./nodes.ts";
import { changes, globalOf, isTrack, type Moment, mostOf, numberAt } from "./tracks.ts";

/** What only an emitter has that stands for an effect of Reforged and Definitive Edition (effects.ts). */
export type EffectLook = {
  /** Whether its texture is grey and takes the team's colour. */
  team: boolean;
  /** Whether its particles go up however it turns, and how high over it they start then. */
  upright: boolean;
  rise: number;
  /** How much nearer the camera than they are they count as being. */
  over: number;
  /** Whether they count as lying on the ground, where they are seen. */
  beneath: boolean;
};

/** A particle emitter as war3-model parses it: a node with what it gives off. */
export type ParsedEmitter = ModelNode & {
  Speed?: unknown;
  Variation?: unknown;
  Latitude?: unknown;
  Gravity?: unknown;
  Width?: unknown;
  Length?: unknown;
  EmissionRate?: unknown;
  Visibility?: unknown;
  LifeSpan?: number;
  Squirt?: boolean;
  FilterMode?: number;
  FrameFlags?: number;
  TailLength?: number;
  Rows?: number;
  Columns?: number;
  Time?: number;
  SegmentColor?: readonly ArrayLike<number>[];
  Alpha?: ArrayLike<number>;
  ParticleScaling?: ArrayLike<number>;
  LifeSpanUVAnim?: ArrayLike<number>;
  DecayUVAnim?: ArrayLike<number>;
  TailUVAnim?: ArrayLike<number>;
  TailDecayUVAnim?: ArrayLike<number>;
  TextureID?: number;
  ReplaceableId?: number;
  PriorityPlane?: number;
  effect?: EffectLook;
};

export type MapEmitter = {
  texture: LayerTexture;
  effect: EffectLook | null;
  /** One of `blends`. */
  blend: number;
  unshaded: boolean;
  unfogged: boolean;
  /** Whether its particles lie flat, the way they go; else they face the camera. */
  flat: boolean;
  /** Whether they stray to its two sides only, not all round. */
  line: boolean;
  /** Whether they move with it once they are born. */
  follows: boolean;
  /** Whether each is a picture where it is, a trail behind it of so many seconds, or both. */
  head: boolean;
  tail: boolean;
  tailLength: number;
  /** The pictures its texture holds, across and down. */
  grid: [number, number];
  /** Three numbers each: the first and last picture, and how often it goes through them, before and after a particle's middle, then its trail's. */
  pages: number[];
  /** How long a particle lives, in seconds, and the part of that at which it is as the middle of the three says. */
  life: number;
  midlife: number;
  /** Red, green, blue and alpha at birth, in the middle and at death, and half a particle's width at each. */
  colors: number[];
  sizes: [number, number, number];
  priority: number;
  /** Where its file has it stand, in no pose, in the model's own space. */
  middle: [number, number, number];
  /** When in a round each of its particles is born, and how long a round is, in seconds. */
  births: Float32Array;
  round: number;
  /** Whether its rounds are apart from its model's loop, so that each copy's begin at a time of their own. */
  apart: boolean;
  /** How likely each of its rounds is to come; 1 for one that always gives. */
  chance: number;
  /** The place of its look (see `lookOfEmitter`) among the model's. */
  look: number;
  /** How far from its model's origin a particle gets. */
  reach: number;
};

/** Texels an emitter's look takes: its matrix's rows; its width, length, speed and latitude; its variation and gravity. */
export const emitterTexels = 5;

/** How many of the particles a model asks for the game gives off (measured in 3.0.1 on the shore's foam, Particles at High). */
export const given = 0.9;

/** The most particles an emitter has in a round. */
const mostBirths = 1024;

const flags = {
  unshaded: 0x8000,
  line: 0x20000,
  unfogged: 0x40000,
  follows: 0x80000,
  flat: 0x100000,
};

/** How an emitter's particles blend, by its own numbers for it. */
const filters = [blends.blend, blends.add, blends.modulate, blends.modulate2x, blends.key];

/** An emitter's particles a second at a moment. */
function rateAt({ EmissionRate, Visibility }: ParsedEmitter, moment: Moment): number {
  return numberAt(Visibility, moment, 1) > 0 ? numberAt(EmissionRate, moment, 0) * given : 0;
}

/** Whether an emitter always gives as many particles, whatever moment of its model's loop it is. */
function isEven({ EmissionRate, Visibility, Squirt }: ParsedEmitter, start: Moment): boolean {
  return !changes(EmissionRate, start) && !changes(Visibility, start) && !Squirt;
}

/**
 * How long a loop can be, in milliseconds, for emitters to have as many particles in it as they are to give: those that do not always
 * give as many have all of a loop's in one round.
 */
export function longestFor(emitters: readonly ParsedEmitter[], start: Moment): number {
  const rates = emitters
    .filter((emitter) => !isEven(emitter, start))
    .map(({ EmissionRate }) => mostOf(EmissionRate, start, 0) * given);
  return (mostBirths * 1000) / Math.max(...rates, 0);
}

/**
 * When an emitter gives off its particles, in seconds, and how long it takes until it does so again: evenly for one that
 * always gives as many, else as its rate has it over the loop, or in bursts at its rate's keys. `period` is how long the view
 * takes to play the loop.
 */
export function birthsOf(
  emitter: ParsedEmitter,
  loop: Loop,
  period: number,
): { births: Float32Array; round: number } {
  const life = emitter.LifeSpan ?? 0;
  const start = momentIn(loop, 0);
  if (isEven(emitter, start)) {
    // One that would have more of them alive at once gives them off more slowly: each lives its time.
    const rate = Math.min(rateAt(emitter, start), mostBirths / life);
    if (rate <= 0 || life <= 0) return { births: new Float32Array(), round: 1 };
    const count = Math.min(Math.max(Math.ceil(rate * life), 1), mostBirths);
    return {
      births: Float32Array.from({ length: count }, (_, i) => i / rate),
      round: count / rate,
    };
  }
  const own = emitter.Squirt ? bursts(emitter, loop, period) : flow(emitter, loop, period);
  // A round is as many loops as a particle lives through.
  const loops = Math.max(Math.ceil(life / Math.max(period, 0.001)), 1);
  // Of more than it may have it gives as many less all through its round.
  const all = own.length * loops;
  const count = Math.min(all, mostBirths);
  const births = Float32Array.from({ length: count }, (_, place) => {
    const at = Math.floor((place * all) / count);
    return (own[at % own.length] ?? 0) + Math.floor(at / own.length) * period;
  });
  return { births, round: loops * period };
}

/**
 * Whether an emitter may give off anything while a sequence plays, which a moment is in; one that gives its particles all at
 * once gives none more where the sequence has ended.
 */
export function givesIn(
  { EmissionRate, Visibility, Squirt }: ParsedEmitter,
  moment: Moment,
): boolean {
  if (Squirt && moment.held && globalOf(EmissionRate) === null) return false;
  const rate = numberAt(EmissionRate, moment, 0) > 0 || changes(EmissionRate, moment);
  return rate && (numberAt(Visibility, moment, 1) > 0 || changes(Visibility, moment));
}

/** What an emitter's file may key of it, besides how it stands. */
export function keyedOf(emitter: ParsedEmitter): unknown[] {
  const { EmissionRate, Visibility, Width, Length, Speed, Latitude, Variation, Gravity } = emitter;
  return [EmissionRate, Visibility, Width, Length, Speed, Latitude, Variation, Gravity];
}

/** In how many steps a loop's changing rate is gone through at most: a file can say by mistake that one lasts for days. */
const mostSteps = 120 * 60;

// The times an emitter's rate has brought forth another particle, over one loop; of too many as many less at each of them.
function flow(emitter: ParsedEmitter, loop: Loop, period: number): number[] {
  const steps = Math.min(Math.max(Math.ceil(period * 120), 1), mostSteps);
  const step = period / steps;
  const rates = Array.from({ length: steps }, (_, i) =>
    rateAt(emitter, momentIn(loop, ((i + 0.5) / steps) * loop.length)),
  );
  const share = Math.min(mostBirths / (rates.reduce((all, rate) => all + rate, 0) * step), 1);
  const births: number[] = [];
  let sum = 0.5;
  for (const [i, rate] of rates.entries()) {
    const more = rate * share * step;
    for (let next = Math.floor(sum) + 1; next <= sum + more; next++) {
      births.push((i + (next - sum) / more) * step);
    }
    sum += more;
  }
  return births;
}

// The times of an emitter that gives as many at once as its rate says, each time it comes to one of its keys: in every round of the
// sequence that they are in.
function bursts(emitter: ParsedEmitter, loop: Loop, period: number): number[] {
  const { EmissionRate, Visibility } = emitter;
  const by = globalOf(EmissionRate) ?? -1;
  const global = loop.globals[by];
  const pace = loop.paces?.[by] ?? 1;
  const [from, length] = global === undefined ? [loop.from, loop.to - loop.from] : [0, global];
  // One without keys gives as many as each round starts.
  const keys = isTrack(EmissionRate)
    ? EmissionRate.Keys.map(({ Frame, Vector }) => ({ at: Frame - from, count: Vector[0] ?? 0 }))
    : [{ at: 0, count: numberAt(EmissionRate, momentIn(loop, 0), 0) }];
  const inRound = keys.filter(
    ({ at }, index) => (at === 0 || (at > 0 && at < length)) && keys[index + 1]?.at !== at,
  );
  const rounds = length > 0 ? Math.max(Math.ceil((loop.length * pace) / length - 1e-6), 1) : 1;
  return Array.from({ length: rounds }, (_, round) => round * length).flatMap((start) =>
    inRound.flatMap(({ at, count }) => {
      const time = (start + at) / pace;
      if (time > 0 && time >= loop.length) return [];
      if (numberAt(Visibility, momentIn(loop, time), 1) <= 0) return [];
      const many = Math.min(Math.max(Math.round(count), 0), mostBirths);
      return new Array<number>(many).fill(time === 0 ? 0 : (time / loop.length) * period);
    }),
  );
}

/** What gives an emitter its look at a moment: `emitterTexels` texels. */
export function lookOfEmitter(
  emitter: ParsedEmitter,
  poseAt: (moment: Moment) => (id: number) => Pose,
) {
  const { Width, Length, Speed, Latitude, Variation, Gravity, PivotPoint } = emitter;
  const [x = 0, y = 0, z = 0] = Array.from(PivotPoint ?? []);
  return {
    at(moment: Moment): number[] {
      const m = mat4.translate(mat4.create(), poseAt(moment)(emitter.ObjectId).matrix, [x, y, z]);
      const number = (value: unknown) => numberAt(value, moment, 0);
      return [
        ...rowOf(m, 0),
        ...rowOf(m, 1),
        ...rowOf(m, 2),
        number(Width),
        number(Length),
        number(Speed),
        (number(Latitude) * Math.PI) / 180,
        number(Variation),
        number(Gravity),
        0,
        0,
      ];
    },
  };
}

/** The poses of a model's nodes at a moment, kept while the same moment is asked for. */
export function posing(nodes: Nodes): (moment: Moment) => (id: number) => Pose {
  let at: Moment | null = null;
  let poses: ((id: number) => Pose) | null = null;
  return (moment) => {
    if (!poses || at !== moment) poses = posesAt(nodes, moment);
    at = moment;
    return poses;
  };
}

/** How far from its model's origin an emitter's particles get, by all that it gives and where it is in the model's animation. */
export function emittedReach(
  { look, life, sizes, tail, tailLength, effect }: Omit<MapEmitter, "reach">,
  { values, looks }: Pick<Animation, "values" | "looks">,
): number {
  let most = 0;
  for (let at = look * 4; at < values.length; at += looks * 4) {
    const of = (place: number) => values[at + place] ?? 0;
    const [width, length, speed, variation, gravity] = [of(12), of(13), of(14), of(16), of(17)];
    const grown = Math.max(
      ...[0, 1, 2].map((axis) => Math.hypot(of(axis), of(4 + axis), of(8 + axis))),
    );
    // Its trail may lie behind where it started.
    const flies =
      Math.abs(speed) * (1 + Math.abs(variation)) * Math.max(life, tail ? tailLength : 0) +
      (Math.abs(gravity) * life ** 2) / 2;
    const own =
      Math.hypot(width, length) / 2 + (effect?.rise ?? 0) + flies + Math.max(...sizes) * 1.5;
    most = Math.max(most, Math.hypot(of(3), of(7), of(11)) + grown * own);
  }
  return most;
}

/**
 * The emitters that give off anything during a loop, as the view draws them; `place` keeps room for an emitter's look among
 * the model's and says where it is.
 */
export function emittersOf(
  model: {
    ParticleEmitters2?: readonly ParsedEmitter[];
    Textures: readonly ParsedTexture[];
    Nodes: Nodes;
  },
  loop: Loop,
  period: number,
  place: (look: ReturnType<typeof lookOfEmitter>) => number,
): Omit<MapEmitter, "reach">[] {
  const poseAt = posing(model.Nodes);
  const start = momentIn(loop, 0);
  return (model.ParticleEmitters2 ?? []).flatMap((emitter): Omit<MapEmitter, "reach">[] => {
    const texture = pictureOf(emitter, model.Textures);
    const sizes = three(emitter.ParticleScaling, 0);
    const alphas = three(emitter.Alpha, 255);
    if (!texture || Math.max(...sizes) <= 0 || Math.max(...alphas) <= 0) return [];
    const { births, round } = birthsOf(emitter, loop, period);
    if (births.length === 0) return [];
    const [x, y, z] = three(emitter.PivotPoint, 0);
    return [
      {
        ...waysOf(emitter),
        ...pagesOf(emitter),
        texture,
        effect: emitter.effect ?? null,
        life: emitter.LifeSpan ?? 0,
        midlife: emitter.Time ?? 0.5,
        colors: alphas.flatMap((alpha, at) => [
          ...three(emitter.SegmentColor?.[at], 1),
          alpha / 255,
        ]),
        sizes,
        priority: emitter.PriorityPlane ?? 0,
        middle: [x, y, z + (emitter.effect?.rise ?? 0)],
        births,
        round,
        apart: isEven(emitter, start),
        chance: 1,
        look: place(lookOfEmitter(emitter, poseAt)),
      },
    ];
  });
}

const three = (values: ArrayLike<number> | undefined, none: number): [number, number, number] => [
  values?.[0] ?? none,
  values?.[1] ?? none,
  values?.[2] ?? none,
];

function pictureOf(
  { ReplaceableId, TextureID }: ParsedEmitter,
  textures: readonly ParsedTexture[],
): LayerTexture | null {
  if (ReplaceableId) return { name: ReplaceableId, across: false, down: false };
  return textureAt(textures, TextureID);
}

// How an emitter's particles go and are drawn, by its flags.
function waysOf(emitter: ParsedEmitter) {
  const has = (flag: number) => ((emitter.Flags ?? 0) & flag) !== 0;
  const frames = emitter.FrameFlags ?? 1;
  return {
    blend: filters[emitter.FilterMode ?? 0] ?? blends.blend,
    unshaded: has(flags.unshaded),
    unfogged: has(flags.unfogged),
    flat: has(flags.flat),
    line: has(flags.line),
    follows: has(flags.follows),
    head: (frames & 1) !== 0,
    tail: (frames & 2) !== 0,
    tailLength: emitter.TailLength ?? 0,
  };
}

// The pictures its texture holds, and which of them its particles go through.
function pagesOf(emitter: ParsedEmitter): Pick<MapEmitter, "grid" | "pages"> {
  const { LifeSpanUVAnim, DecayUVAnim, TailUVAnim, TailDecayUVAnim } = emitter;
  const stretches = [LifeSpanUVAnim, DecayUVAnim, TailUVAnim, TailDecayUVAnim];
  return {
    grid: [Math.max(emitter.Columns ?? 1, 1), Math.max(emitter.Rows ?? 1, 1)],
    pages: stretches.flatMap((pages) => three(pages, 0)),
  };
}
