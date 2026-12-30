/**
 * A model's animation, sampled for the graphics card: the pose of each bone, and the colour, alpha and texture movement
 * of each geoset and layer, at a fixed rate over a loop, so the view can play it on every copy of the model at once, each
 * copy at its own point (the game starts each unit's Stand at its own time). At `sampleRate` the steps do not show; a loop
 * too long for `usualFrames` at that rate is sampled less often, down to `leastRate`, and then the card goes evenly through each
 * frame, from how it starts to how it ends: not to the start of the next one where something comes round in between, or it would be
 * seen going back, nor where something is to jump to another value.
 */
import { facing, facingOf, type Nodes, type Pose, posesAt, withParents } from "./nodes.ts";
import { comesToKey, type Moment, roundIn, type Track } from "./tracks.ts";

/** Frames a second the view samples an animation at. */
export const sampleRate = 30;
/** The most frames kept of one animation (four seconds at `sampleRate`), unless they would come too seldom. */
const usualFrames = 120;
/**
 * The fewest frames a second: between two that are half a turn apart a part would shrink to nothing. And the most frames there are for
 * that, which are a hundred seconds.
 */
const leastRate = 10;
const mostFrames = 1000;

/** An animation as the shaders read it: the poses and the looks each in rows, or in one row where they never change. */
export type Animation = {
  /** Frames in the loop; one for a model that keeps still. */
  frames: number;
  /** Frames a second it plays at. */
  rate: number;
  /**
   * How many rows it is from one frame to the next where the card goes evenly through them, and 0 where each frame is one row and
   * stands until the next. A frame then goes from its own row to the one after: that is the next frame's, with one more after
   * the last, or, with 2, one that says how the frame ends.
   */
  stride: 0 | 1 | 2;
  /** The sets of bones whose poses it has; none for a model that is stored as it stands (see model.ts). */
  bones: number;
  /**
   * Texels of four numbers a set of bones has: the three rows of its matrix; in a model with bones that face the camera, the
   * point it turns to it about, and how (see nodes.ts); and where some do so about one axis, how what turns is turned itself.
   */
  boneTexels: 3 | 4 | 5;
  poses: Float32Array;
  /** How many rows the poses are. */
  poseFrames: number;
  /** Texels of what else changes: a geoset's colour and alpha, and three a layer (see model.ts). */
  looks: number;
  values: Float32Array;
};

/** The way an animation goes round. */
export type Loop = {
  /** The first and last frame of the sequence, in milliseconds. */
  from: number;
  to: number;
  /** The frame it stays at, as a thing that lies dead does at its Death's last; null for one that goes round. */
  hold: number | null;
  /** The model's global sequences' lengths. */
  globals: readonly number[];
  /** How long it is: the sequence's length, or more where global sequences go round beside it. */
  length: number;
};

/** The moment a loop is at, `time` milliseconds after its start, and a `step` after that in which nothing comes round. */
export function momentIn({ from, to, hold, globals }: Loop, time: number, step = 0): Moment {
  const length = to - from;
  const at = hold ?? from + (length > 0 ? roundIn(length, time, step) : 0);
  return { from, to, at, held: hold !== null, globals, time, step };
}

/** How far a loop may be from a whole number of rounds of a global sequence, in milliseconds. */
const near = 40;
/** The most rounds of its sequence a loop has, and how long, in milliseconds, no more are added to it. */
const mostRounds = 8;
const longEnough = 30_000;

/**
 * How long to sample a sequence of `length` beside the global sequences `globals` that a model goes by: once round, or as
 * many times as it takes for every one of them to come round as well. One that keeps still itself (`moves` false) takes the
 * longest global one.
 */
export function loopLength(length: number, moves: boolean, globals: readonly number[]): number {
  const longest = Math.max(0, ...globals);
  if (longest === 0) return length;
  if (!moves || length === 0) return longest;
  const comesRound = (rounds: number) =>
    globals.every((global) => {
      const over = (length * rounds) % global;
      return Math.min(over, global - over) <= near;
    });
  const most = Math.min(Math.max(Math.floor(longEnough / length), 1), mostRounds);
  for (let rounds = 1; rounds <= most; rounds++) {
    if (comesRound(rounds)) return length * rounds;
  }
  return length * Math.min(Math.ceil(longest / length), most);
}

/** What sampling needs of a model: its loop, its nodes, the sets of them that move its vertices, and what else changes. */
export type Sampled = {
  loop: Loop;
  nodes: Nodes;
  /** The sets of nodes whose poses are kept, in order: a vertex moves by the mean of a set's (see mdx.ts). */
  bones: readonly (readonly number[])[];
  /** Those of the values that nodes and `look` go by that stand until their next key (`isStepped`). */
  stepped: readonly Track[];
  /** Texels of four numbers `look` gives. */
  looks: number;
  look(moment: Moment, into: Float32Array): void;
};

// Writes the mean of poses from `at` on: its matrix's three rows and, with more texels, what the first that faces the
// camera turns about, and how, and how that is turned itself.
function writeMean(poses: readonly Pose[], texels: number, into: Float32Array, at: number): void {
  for (let row = 0; row < 3; row++) {
    for (let column = 0; column < 4; column++) {
      let sum = 0;
      for (const { matrix } of poses) sum += matrix[column * 4 + row] ?? 0;
      into[at + row * 4 + column] = poses.length > 0 ? sum / poses.length : row === column ? 1 : 0;
    }
  }
  const turned = poses.find((pose) => pose.facing !== facing.none);
  if (texels < 4 || !turned) return;
  into.set(turned.about, at + 12);
  into[at + 15] = turned.facing;
  if (texels > 4) into.set(turned.turned, at + 16);
}

// Has each set's last texel, a turn, be of the two that say the same the one nearer the row before's: the card mixes them.
function alignTurns(poses: Float32Array, size: number): void {
  for (let at = 16; at < poses.length; at += 20) {
    const before = at - size;
    let alike = 0;
    for (let i = 0; before >= 0 && i < 4; i++)
      alike += (poses[at + i] ?? 0) * (poses[before + i] ?? 0);
    for (let i = at; alike < 0 && i < at + 4; i++) poses[i] = -(poses[i] ?? 0);
  }
}

/** How many frames a loop is sampled in, and how many of them play a second. */
export function framesOf({ length }: Pick<Loop, "length">): { frames: number; rate: number } {
  const wanted = Math.max(Math.ceil((length * sampleRate) / 1000), 1);
  if (wanted <= usualFrames) return { frames: wanted, rate: sampleRate };
  const least = Math.ceil((length * leastRate) / 1000);
  const frames = Math.min(Math.max(usualFrames, least), mostFrames);
  return { frames, rate: (frames * 1000) / length };
}

/** Samples a model's loop from its start, in the frames that `framesOf` says. */
export function sampleAnimation(sampled: Sampled): Animation {
  const { loop, nodes, bones, stepped, looks, look } = sampled;
  const { frames, rate } = framesOf(loop);
  const ways = [...withParents(nodes, bones.flat())].map((id) => facingOf(nodes[id]));
  const most = Math.max(facing.none, ...ways);
  const boneTexels = most === facing.none ? 3 : most === facing.full ? 4 : 5;
  const size = bones.length * boneTexels * 4;

  const rowAt = (moment: Moment): Row => {
    const poses = new Float32Array(size);
    const values = new Float32Array(looks * 4);
    const pose = posesAt(nodes, moment);
    bones.forEach((set, index) => {
      writeMean(set.map(pose), boneTexels, poses, index * boneTexels * 4);
    });
    look(moment, values);
    return { poses, values };
  };
  const { rows, stride } =
    rate < sampleRate ? steps(loop, frames, stepped, rowAt) : ticks(loop, frames, rowAt);
  const poses = joined(rows.map((row) => row.poses));
  const values = joined(rows.map((row) => row.values));
  if (boneTexels > 4) alignTurns(poses, size);
  const [stands, lasts] = [isStill(poses, rows.length), isStill(values, rows.length)];
  const still = stands && lasts;
  return {
    frames: still ? 1 : frames,
    rate,
    stride: still ? 0 : stride,
    bones: bones.length,
    boneTexels,
    poses: stands ? poses.slice(0, size) : poses,
    poseFrames: stands ? 1 : rows.length,
    looks,
    values: lasts ? values.slice(0, looks * 4) : values,
  };
}

/** How a model is at a moment. */
type Row = { poses: Float32Array; values: Float32Array };
type Rows = Pick<Animation, "stride"> & { rows: Row[] };

// The rows of a loop whose frames stand until the next.
function ticks(loop: Loop, frames: number, rowAt: (moment: Moment) => Row): Rows {
  const times = Array.from({ length: frames }, (_, frame) => (frame * 1000) / sampleRate);
  return { rows: times.map((time) => rowAt(momentIn(loop, time))), stride: 0 };
}

// Those of one that the card goes evenly through. A frame ends as the next starts, but for one in which something comes round, or to
// a key that it stands until.
function steps(
  loop: Loop,
  frames: number,
  stepped: readonly Track[],
  rowAt: (moment: Moment) => Row,
): Rows {
  // Divided last: what comes round just as a frame starts is at its start then.
  const timeOf = (frame: number) => (frame * loop.length) / frames;
  const starts = Array.from({ length: frames }, (_, frame) => rowAt(momentIn(loop, timeOf(frame))));
  const ends = starts.map((_, frame) => {
    const next = starts[frame + 1];
    const ended = momentIn(loop, timeOf(frame), timeOf(1));
    const jumps = stepped.some((track) => comesToKey(track, ended));
    return next && !comesRound(ended) && !jumps ? next : rowAt(ended);
  });
  const goesOn = (end: Row, frame: number) => {
    const next = starts[frame + 1];
    return !next || end === next || isSame(end, next);
  };
  return ends.every(goesOn)
    ? { rows: [...starts, ...ends.slice(-1)], stride: 1 }
    : { rows: starts.flatMap((start, frame) => [start, ends[frame] ?? start]), stride: 2 };
}

// Whether anything that goes round is at its end as a step ends, but for how exactly a number is kept.
function comesRound({ from, to, globals, time, step }: Moment): boolean {
  return [to - from, ...globals].some(
    (length) => length > 0 && roundIn(length, time, step) > length - 1e-6,
  );
}

const isSame = (one: Row, other: Row): boolean =>
  isStill(joined([one.poses, other.poses]), 2) && isStill(joined([one.values, other.values]), 2);

function joined(rows: readonly Float32Array[]): Float32Array {
  const size = rows[0]?.length ?? 0;
  const all = new Float32Array(size * rows.length);
  rows.forEach((row, index) => {
    all.set(row, index * size);
  });
  return all;
}

/** Whether each of `frames` frames of numbers is the first. */
export function isStill(numbers: Float32Array, frames: number): boolean {
  const size = numbers.length / frames;
  for (let i = size; i < numbers.length; i++) {
    if (Math.abs((numbers[i] ?? 0) - (numbers[i % size] ?? 0)) > 1e-4) return false;
  }
  return true;
}
