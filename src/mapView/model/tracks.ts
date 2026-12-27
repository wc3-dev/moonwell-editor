/**
 * The values a model's file gives key by key, read at a moment: how far its sequence has come, and how long its global
 * sequences, which go round by themselves, have run.
 */
import { quat } from "gl-matrix";

/** A value that changes over time, as war3-model parses it. */
export type Track = {
  LineType?: number;
  GlobalSeqId?: number | null;
  Keys: readonly {
    Frame: number;
    Vector: ArrayLike<number>;
    InTan?: ArrayLike<number>;
    OutTan?: ArrayLike<number>;
  }[];
};

/** When a model is looked at, in milliseconds. */
export type Moment = {
  /** The first and last frame of its sequence, and the one it is at. */
  from: number;
  to: number;
  at: number;
  /** Whether it stays there. */
  held: boolean;
  /** The lengths of its global sequences, and how long they have run. */
  globals: readonly number[];
  time: number;
  /** How much later than `time` it is, when nothing has come round since: what would have is at its end. */
  step?: number;
};

/** war3-model's LineType. */
const lines = { stepped: 0, linear: 1, hermite: 2, bezier: 3 };

// How much of each of a stretch's four points counts `t` along it: its start, the two that bend it, and its end.
function shares(line: number, t: number): [number, number, number, number] {
  const s = 1 - t;
  if (line === lines.bezier) return [s * s * s, 3 * t * s * s, 3 * t * t * s, t * t * t];
  if (line === lines.hermite) {
    return [t * t * (2 * t - 3) + 1, t * t * (t - 2) + t, t * t * (t - 1), t * t * (3 - 2 * t)];
  }
  return [s, 0, 0, t];
}

/**
 * Where a track is at a moment, and the frames it goes round between. A global sequence of no length stays at its start,
 * which gives the one key such a track has, whatever its frame (seen in 3.0.1).
 */
function placeOf(track: Track, moment: Moment): { at: number; from: number; to: number } {
  const length =
    typeof track.GlobalSeqId === "number" ? moment.globals[track.GlobalSeqId] : undefined;
  if (length === undefined) return moment;
  return length > 0
    ? { at: roundIn(length, moment.time, moment.step), from: 0, to: length }
    : { at: 0, from: 0, to: Number.POSITIVE_INFINITY };
}

/** How far into its round of `length` something is a `step` after a time: at most at its end. */
export const roundIn = (length: number, time: number, step = 0): number =>
  Math.min((time % length) + step, length);

/** A track's value at a moment: a number, a vector or a turn as its keys have it; null when none of them are in its range. */
export function valueAt(track: Track | null | undefined, moment: Moment): number[] | null {
  if (!track?.Keys?.length) return null;
  const { at, from, to } = placeOf(track, moment);
  let after = 0;
  let last = track.Keys.length;
  while (after < last) {
    const middle = (after + last) >> 1;
    if ((track.Keys[middle]?.Frame ?? 0) <= at) after = middle + 1;
    else last = middle;
  }
  const inRange = (index: number) => {
    const key = track.Keys[index];
    return key && key.Frame >= from && key.Frame <= to ? key : undefined;
  };
  const start = inRange(after - 1);
  const end = inRange(after);
  if (!start || !end) {
    const only = start ?? end;
    return only ? Array.from(only.Vector) : null;
  }
  const line = track.LineType ?? lines.linear;
  if (line === lines.stepped) return Array.from(start.Vector);
  const t = (at - start.Frame) / (end.Frame - start.Frame);
  if (start.Vector.length === 4) {
    const [a, b] = [quatOf(start.Vector), quatOf(end.Vector)];
    const made = quat.slerp(quat.create(), a, b, t);
    // The tangents of turns are turns too. One of nothing, as World Editor gives a key it makes, counts for nothing.
    const [leaves, comes] = [start.OutTan, end.InTan];
    if (line !== lines.linear && (isSome(leaves) || isSome(comes))) {
      const [from, to] = [isSome(leaves) ? quatOf(leaves) : a, isSome(comes) ? quatOf(comes) : b];
      quat.slerp(made, made, quat.slerp(quat.create(), from, to, t), 2 * t * (1 - t));
    }
    return Array.from(made);
  }
  const [a, b, c, d] = shares(line, t);
  return Array.from(
    start.Vector,
    (value, i) =>
      value * a +
      (start.OutTan?.[i] ?? 0) * b +
      (end.InTan?.[i] ?? 0) * c +
      (end.Vector[i] ?? 0) * d,
  );
}

const isSome = (tangent: ArrayLike<number> | undefined): tangent is ArrayLike<number> =>
  tangent !== undefined && Array.from(tangent).some((part) => part !== 0);

// A turn as a file has it, brought to length 1; none for one of nothing.
function quatOf(v: ArrayLike<number>): quat {
  const turn = quat.fromValues(v[0] ?? 0, v[1] ?? 0, v[2] ?? 0, v[3] ?? 1);
  return quat.length(turn) > 0 ? quat.normalize(turn, turn) : quat.create();
}

/** Whether a value has keys. */
export const isTrack = (value: unknown): value is Track =>
  typeof value === "object" && value !== null && "Keys" in value;

/** A number that may be keyed, at a moment; `fallback` where the file gives none. */
export function numberAt(value: unknown, moment: Moment, fallback: number): number {
  if (typeof value === "number") return value;
  return (isTrack(value) ? valueAt(value, moment)?.[0] : undefined) ?? fallback;
}

/** The same for a number that can only be one of its keys', such as a texture's: the one of the key before, whatever its kind. */
export const stepAt = (value: unknown, moment: Moment, fallback: number): number =>
  numberAt(isTrack(value) ? { ...value, LineType: lines.stepped } : value, moment, fallback);

/** At most how much a number that may be keyed gets to while its sequence plays; `fallback` where the file gives none. */
export function mostOf(value: unknown, moment: Moment, fallback: number): number {
  if (!isTrack(value) || !changes(value, moment)) return numberAt(value, moment, fallback);
  const { from, to } = placeOf(value, moment);
  const keys = value.Keys.filter((key) => key.Frame >= from && key.Frame <= to);
  // A curve stays among its keys and what bends it.
  return Math.max(
    ...keys.flatMap(({ Vector, InTan, OutTan }) =>
      [Vector, InTan, OutTan].map((part) => part?.[0] ?? Number.NEGATIVE_INFINITY),
    ),
  );
}

/** A vector that may be keyed, at a moment; `fallback` where the file gives none. */
export function vectorAt(value: unknown, moment: Moment, fallback: number[]): number[] {
  if (isTrack(value)) return valueAt(value, moment) ?? fallback;
  const plain = value as ArrayLike<number> | null | undefined;
  return plain && typeof plain === "object" && plain.length > 0 ? Array.from(plain) : fallback;
}

/** Whether a value changes while its sequence plays: it has keys in its range that differ. */
export function changes(value: unknown, moment: Moment): boolean {
  if (!isTrack(value) || (moment.held && globalOf(value) === null)) return false;
  const { from, to } = placeOf(value, moment);
  if (to === Number.POSITIVE_INFINITY) return false;
  const keys = value.Keys.filter((key) => key.Frame >= from && key.Frame <= to);
  const first = keys[0]?.Vector;
  const same = (vector: ArrayLike<number> | undefined) =>
    !vector ||
    !first ||
    Array.from(first).every((part, i) => Math.abs(part - (vector[i] ?? 0)) < 1e-4);
  return keys.length > 1 && !keys.every((key) => same(key.Vector));
}

/** The global sequence a value goes by; null when it goes by the model's own, or is not keyed. */
export function globalOf(value: unknown): number | null {
  return isTrack(value) && typeof value.GlobalSeqId === "number" ? value.GlobalSeqId : null;
}
