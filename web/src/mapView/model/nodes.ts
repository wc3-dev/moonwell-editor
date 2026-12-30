/**
 * How a model's nodes (its bones, helpers and emitters) stand at a moment: each moved, turned and scaled about its pivot by
 * its own tracks, then as its parent is. A billboarded node faces the camera, so of it and what hangs on it the pose holds how
 * they stand before they are turned to the camera, the point they are turned about, and by which axis.
 */
import { mat3, mat4, quat, vec3 } from "gl-matrix";
import { changes, globalOf, type Moment, type Track, valueAt } from "./tracks.ts";

/** A node as war3-model parses it. */
export type ModelNode = {
  ObjectId: number;
  Parent?: number | null;
  PivotPoint?: ArrayLike<number>;
  Flags?: number;
  Translation?: Track;
  Rotation?: Track;
  Scaling?: Track;
};

/** The parts of a node's flags that say what it does not take from its parent, and how it faces the camera. */
const flags = { apartTurn: 2, apartScale: 4, faces: 8, roundX: 16, roundY: 32, roundZ: 64 };

/**
 * How a node faces the camera: not at all, with its x axis toward it and z up the screen, or turned about its own x, y or z
 * axis alone until it faces it as nearly as it can.
 */
export const facing = { none: 0, full: 1, roundX: 2, roundY: 3, roundZ: 4 };

/**
 * A node's pose: what moves its points, and the point it turns to the camera about, and how. `turned` is how the node that
 * faces the camera about one of its axes is turned itself, which what hangs on it goes by too.
 */
export type Pose = { matrix: mat4; about: vec3; facing: number; turned: quat };

type Posed = Pose & { turn: quat; scale: vec3 };

/** How a node itself faces the camera: one of `facing`. */
export function facingOf(node: ModelNode | null | undefined): number {
  const own = node?.Flags ?? 0;
  if (own & flags.faces) return facing.full;
  if (own & flags.roundX) return facing.roundX;
  if (own & flags.roundY) return facing.roundY;
  return own & flags.roundZ ? facing.roundZ : facing.none;
}

/** The nodes a model has, by their numbers. */
export type Nodes = readonly (ModelNode | null | undefined)[];

/** The poses of a model's nodes at a moment, each worked out when it is first asked for. */
export function posesAt(nodes: Nodes, moment: Moment): (id: number) => Pose {
  const known = new Map<number, Posed>();
  const poseOf = (id: number): Posed => {
    const before = known.get(id);
    if (before) return before;
    const node = nodes[id];
    const made: Posed = {
      matrix: mat4.create(),
      about: vec3.create(),
      facing: facing.none,
      turned: quat.create(),
      turn: quat.create(),
      scale: vec3.fromValues(1, 1, 1),
    };
    // Known before its parent is asked for, so that nodes that name each other as parents do not go round for ever.
    known.set(id, made);
    if (!node) return made;
    const parentId = node.Parent;
    const parent = typeof parentId === "number" && nodes[parentId] ? poseOf(parentId) : null;
    const own = node.Flags ?? 0;
    const pivot = vec3.fromValues(...three(node.PivotPoint, 0));
    const move = vec3.fromValues(...three(valueAt(node.Translation, moment), 0));
    const turn = quat.fromValues(...four(valueAt(node.Rotation, moment)));
    const scale = vec3.fromValues(...three(valueAt(node.Scaling, moment), 1));
    const apartTurn = (own & flags.apartTurn) !== 0;
    const apartScale = (own & flags.apartScale) !== 0;
    if (parent && !apartTurn) quat.multiply(made.turn, parent.turn, turn);
    else quat.copy(made.turn, turn);
    if (parent && !apartScale) vec3.multiply(made.scale, parent.scale, scale);
    else vec3.copy(made.scale, scale);
    if (parent && apartScale) {
      // Its pivot goes where its parent takes it, and the rest is by the turn alone: a scale of 0 could not be taken out again.
      vec3.add(move, pivot, move);
      vec3.subtract(move, vec3.transformMat4(move, move, parent.matrix), pivot);
      mat4.fromRotationTranslationScaleOrigin(made.matrix, made.turn, move, scale, pivot);
    } else {
      const inParent = quat.clone(turn);
      if (parent && apartTurn)
        quat.multiply(inParent, quat.invert(quat.create(), parent.turn), turn);
      mat4.fromRotationTranslationScaleOrigin(made.matrix, inParent, move, scale, pivot);
      if (parent) mat4.multiply(made.matrix, parent.matrix, made.matrix);
    }
    made.facing = facingOf(node);
    if (made.facing !== facing.none) {
      vec3.transformMat4(made.about, pivot, made.matrix);
      // It keeps its own turn, but not its parents', if it took that.
      if (made.facing === facing.full && parent && !apartTurn) {
        const back = mat4.fromQuat(mat4.create(), quat.invert(quat.create(), parent.turn));
        const at = mat4.fromTranslation(mat4.create(), made.about);
        mat4.multiply(at, at, back);
        mat4.translate(at, at, vec3.negate(vec3.create(), made.about));
        mat4.multiply(made.matrix, at, made.matrix);
        quat.copy(made.turn, turn);
      }
      if (made.facing !== facing.full) made.turned = turnedIn(made.matrix, made.facing);
    } else if (parent && parent.facing !== facing.none) {
      made.facing = parent.facing;
      vec3.copy(made.about, parent.about);
      quat.copy(made.turned, parent.turned);
    }
    return made;
  };
  return poseOf;
}

// How a node that turns about one of its axes is turned by its matrix: that axis as it is there, and the one that is to face the
// camera, x or for x itself y, as near to there as it can be.
function turnedIn(matrix: mat4, way: number): quat {
  const column = (at: number) =>
    vec3.fromValues(matrix[at * 4] ?? 0, matrix[at * 4 + 1] ?? 0, matrix[at * 4 + 2] ?? 0);
  const round = way === facing.roundX ? 0 : way === facing.roundY ? 1 : 2;
  const axis = vec3.normalize(vec3.create(), column(round));
  const side = vec3.cross(vec3.create(), axis, column(round === 0 ? 1 : 0));
  vec3.normalize(side, side);
  const front = vec3.cross(vec3.create(), side, axis);
  // The third axis is where those two have it, also in a mirrored node.
  const [x, y, z] = [
    [axis, front, side],
    [front, axis, vec3.negate(vec3.create(), side)],
    [front, side, axis],
  ][round] as [vec3, vec3, vec3];
  const turn = quat.fromMat3(
    quat.create(),
    mat3.fromValues(...three(x, 0), ...three(y, 0), ...three(z, 0)),
  );
  return quat.normalize(turn, turn);
}

const three = (v: ArrayLike<number> | null | undefined, none: number): [number, number, number] =>
  v ? [v[0] ?? none, v[1] ?? none, v[2] ?? none] : [none, none, none];

const four = (v: ArrayLike<number> | null): [number, number, number, number] =>
  v ? [v[0] ?? 0, v[1] ?? 0, v[2] ?? 0, v[3] ?? 1] : [0, 0, 0, 1];

/** The nodes given and those they hang on. */
export function withParents(nodes: Nodes, ids: Iterable<number>): Set<number> {
  const found = new Set<number>();
  for (const id of ids) {
    for (let at: number | null | undefined = id; typeof at === "number" && !found.has(at); ) {
      found.add(at);
      at = nodes[at]?.Parent;
    }
  }
  return found;
}

const tracksOf = (node: ModelNode) => [node.Translation, node.Rotation, node.Scaling];

/** Whether any of the nodes given moves while the sequence plays, and the global sequences they go by. */
export function motionOf(
  nodes: Nodes,
  ids: Iterable<number>,
  moment: Moment,
): { moves: boolean; own: boolean; globals: Set<number> } {
  const globals = new Set<number>();
  let own = false;
  for (const id of ids) {
    const node = nodes[id];
    if (!node) continue;
    for (const track of tracksOf(node)) {
      if (!changes(track, moment)) continue;
      const global = globalOf(track);
      if (global === null) own = true;
      else globals.add(global);
    }
  }
  return { moves: own || globals.size > 0, own, globals };
}
