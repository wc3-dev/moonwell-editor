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
  /** The lengths of its global sequences, how fast each goes (see `Loop`), and how long they have run. */
  globals: readonly number[];
  paces?: readonly number[];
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

/** Where a track is at a moment and where it was the moment's step before, and the frames it goes round between. */
type Place = { at: number; before: number; from: number; to: number };

/**
 * The place of a track at a moment. A global sequence of no length stays at its start, which gives the one key such a track has,
 * whatever its frame (seen in 3.0.1).
 */
function placeOf(track: Track, moment: Moment): Place {
  const { at, from, to, held, globals, paces, time, step = 0 } = moment;
  const global = globalOf(track) ?? -1;
  const length = globals[global];
  if (length === undefined) {
    const before = held || !step || to <= from ? at : from + roundIn(to - from, time);
    return { at, before, from, to };
  }
  const pace = paces?.[global] ?? 1;
  const [run, more] = [time * pace, step * pace];
  return length > 0
    ? { at: roundIn(length, run, more), before: roundIn(length, run), from: 0, to: length }
    : { at: 0, before: 0, from: 0, to: Number.POSITIVE_INFINITY };
}

/** The place of the first key after a frame among a track's. */
function keyAfter({ Keys }: Track, frame: number): number {
  let after = 0;
  let last = Keys.length;
  while (after < last) {
    const middle = (after + last) >> 1;
    if ((Keys[middle]?.Frame ?? 0) <= frame) after = middle + 1;
    else last = middle;
  }
  return after;
}

/**
 * How far into its round of `length` something is a `step` after a time: at most at its end. One that has come to its end at that time,
 * but for how exactly a number is kept, starts the next.
 */
export function roundIn(length: number, time: number, step = 0): number {
  const over = time % length;
  return Math.min((length - over < 1e-6 ? 0 : over) + step, length);
}

/**
 * A track's value at a moment: a number, a vector or a turn as its keys have it; null when none of them are in its range. One whose
 * values stand until the next key has that of the moment's step before: it comes to another at once, not on the way there.
 */
export function valueAt(track: Track | null | undefined, moment: Moment): number[] | null {
  if (!track?.Keys?.length) return null;
  const line = track.LineType ?? lines.linear;
  const { at, before, from, to } = placeOf(track, moment);
  const after = keyAfter(track, line === lines.stepped ? before : at);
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

/** Whether a value stands until its next key, and has another at one of them while its sequence plays. */
export const isStepped = (value: unknown, moment: Moment): value is Track =>
  isTrack(value) && value.LineType === lines.stepped && changes(value, moment);

/** Whether a track comes to another key in the step before a moment, but for how exactly a number is kept. */
export function comesToKey(track: Track, moment: Moment): boolean {
  const { at, before } = placeOf(track, moment);
  return keyAfter(track, before) !== keyAfter(track, at + 1e-6);
}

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
  // A curve stays among its keys and what bends it. Hermite's tangents say how steep it is, and going down to a key it is over that.
  const steep = value.LineType === lines.hermite;
  return Math.max(
    ...keys.flatMap(({ Vector, InTan, OutTan }) => [
      Vector[0] ?? Number.NEGATIVE_INFINITY,
      ...[InTan, OutTan].map((part) => {
        const tangent = part?.[0] ?? Number.NEGATIVE_INFINITY;
        return steep ? Math.abs(tangent) : tangent;
      }),
    ]),
  );
}

/** A vector that may be keyed, at a moment; `fallback` where the file gives none. */
export function vectorAt(value: unknown, moment: Moment, fallback: number[]): number[] {
  if (isTrack(value)) return valueAt(value, moment) ?? fallback;
  const plain = value as ArrayLike<number> | null | undefined;
  return plain && typeof plain === "object" && plain.length > 0 ? Array.from(plain) : fallback;
}

/** Whether a value changes while its sequence plays: it has keys in its range that differ, or that are bent away from. */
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
  if (keys.length < 2) return false;
  if (!keys.every((key) => same(key.Vector))) return true;
  const line = value.LineType ?? lines.linear;
  if (!first || (line !== lines.hermite && line !== lines.bezier)) return false;
  // What bends it leaves each key but the last, and comes to each but the first. Turns are bent by turns, others by the kind.
  const tangents = keys.flatMap(({ InTan, OutTan }, index) => [
    index > 0 ? InTan : undefined,
    index < keys.length - 1 ? OutTan : undefined,
  ]);
  if (line === lines.hermite && first.length !== 4) return tangents.some(isSome);
  if (first.length !== 4) return !tangents.every(same);
  const turn = quatOf(first);
  return tangents.some(
    (tangent) => isSome(tangent) && Math.abs(quat.dot(quatOf(tangent), turn)) < 1 - 1e-6,
  );
}

/** The global sequence a value goes by; null when it goes by the model's own, or is not keyed. */
export function globalOf(value: unknown): number | null {
  return isTrack(value) && typeof value.GlobalSeqId === "number" ? value.GlobalSeqId : null;
}
