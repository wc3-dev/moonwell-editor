/**
 * A model's animation, sampled for the graphics card: the pose of each bone, and the colour, alpha and texture movement
 * of each geoset and layer, at a fixed rate over a loop, so the view can play it on every copy of the model at once, each
 * copy at its own point (the game starts each unit's Stand at its own time). At `sampleRate` the steps do not show; a loop
 * too long for `mostFrames` at that rate is sampled less often, and then the card goes evenly from frame to frame.
 */
import { facing, facingOf, type Nodes, type Pose, posesAt, withParents } from "./nodes.ts";
import type { Moment } from "./tracks.ts";

/** Frames a second the view samples an animation at. */
export const sampleRate = 30;
/** The most frames kept of one animation (four seconds at `sampleRate`). */
const mostFrames = 120;

/** An animation as the shaders read it: the poses and the looks each a row a frame, or one row where they never change. */
export type Animation = {
  /** Frames in the loop; one for a model that keeps still. */
  frames: number;
  /** Frames a second it plays at. */
  rate: number;
  /** The sets of bones whose poses it has; none for a model that is stored as it stands (see model.ts). */
  bones: number;
  /**
   * Texels of four numbers a set of bones has: the three rows of its matrix and, in a model with bones that face the camera,
   * the point it turns to it about, and how (see nodes.ts).
   */
  boneTexels: 3 | 4;
  poses: Float32Array;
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

/** The moment a loop is at, `time` milliseconds after its start. */
export function momentIn({ from, to, hold, globals }: Loop, time: number): Moment {
  const length = to - from;
  const at = hold ?? from + (length > 0 ? time % length : 0);
  return { from, to, at, held: hold !== null, globals, time };
}

/** How far a loop may be from a whole number of rounds of a global sequence, in milliseconds. */
const near = 40;
/** The most rounds of its sequence a loop has. */
const mostRounds = 8;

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
  for (let rounds = 1; rounds <= mostRounds; rounds++) {
    if (comesRound(rounds)) return length * rounds;
  }
  return length * Math.min(Math.ceil(longest / length), mostRounds);
}

/** What sampling needs of a model: its loop, its nodes, the sets of them that move its vertices, and what else changes. */
export type Sampled = {
  loop: Loop;
  nodes: Nodes;
  /** The sets of nodes whose poses are kept, in order: a vertex moves by the mean of a set's (see mdx.ts). */
  bones: readonly (readonly number[])[];
  /** Texels of four numbers `look` gives. */
  looks: number;
  look(moment: Moment, into: Float32Array): void;
};

// Writes the mean of poses from `at` on: its matrix's three rows and, with four texels, what the first that faces the
// camera turns about, and how.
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
}

/** How many frames a loop is sampled in, and how many of them play a second. */
export function framesOf({ length }: Pick<Loop, "length">): { frames: number; rate: number } {
  const wanted = Math.max(Math.ceil((length * sampleRate) / 1000), 1);
  const frames = Math.min(wanted, mostFrames);
  return { frames, rate: wanted > mostFrames ? (frames * 1000) / length : sampleRate };
}

/** Samples a model's loop from its start, `sampleRate` frames a second. */
export function sampleAnimation({ loop, nodes, bones, looks, look }: Sampled): Animation {
  const { frames, rate } = framesOf(loop);
  const turns = [...withParents(nodes, bones.flat())].some((id) => facingOf(nodes[id]));
  const boneTexels = turns ? 4 : 3;
  const size = bones.length * boneTexels * 4;
  const poses = new Float32Array(frames * size);
  const values = new Float32Array(frames * looks * 4);
  for (let frame = 0; frame < frames; frame++) {
    const moment = momentIn(loop, (frame * 1000) / rate);
    const pose = posesAt(nodes, moment);
    bones.forEach((set, index) => {
      const at = frame * size + index * boneTexels * 4;
      writeMean(set.map(pose), boneTexels, poses, at);
    });
    look(moment, values.subarray(frame * looks * 4, (frame + 1) * looks * 4));
  }
  const [stands, lasts] = [isStill(poses, frames), isStill(values, frames)];
  return {
    frames: stands && lasts ? 1 : frames,
    rate,
    bones: bones.length,
    boneTexels,
    poses: stands ? poses.slice(0, size) : poses,
    poseFrames: stands ? 1 : frames,
    looks,
    values: lasts ? values.slice(0, looks * 4) : values,
  };
}

/** Whether each of `frames` frames of numbers is the first. */
export function isStill(numbers: Float32Array, frames: number): boolean {
  const size = numbers.length / frames;
  for (let i = size; i < numbers.length; i++) {
    if (Math.abs((numbers[i] ?? 0) - (numbers[i % size] ?? 0)) > 1e-4) return false;
  }
  return true;
}

/** The most a look's fourth number, a geoset's alpha, is over an animation's frames. */
export function mostAlpha({ looks, values }: Animation, look: number): number {
  let most = 0;
  for (let at = look * 4 + 3; at < values.length; at += looks * 4)
    most = Math.max(most, values[at] ?? 0);
  return most;
}

/** Whether the card is to go evenly from one frame to the next. */
export const isSparse = ({ frames, rate }: Animation): boolean => frames > 1 && rate < sampleRate;
