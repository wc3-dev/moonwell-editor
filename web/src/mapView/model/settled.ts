import { mat4, vec3 } from "gl-matrix";
import type { MapGeoset, MapModel } from "./model.ts";
import { facing } from "./nodes.ts";

/** A model whose bones keep still and do not face the camera, moved into its one pose; any other as it is. */
export function settled(model: MapModel): MapModel {
  const { animation } = model;
  const { poses, bones, boneTexels } = animation;
  if (bones === 0 || animation.poseFrames > 1) return model;
  for (let at = 15; at < poses.length && boneTexels > 3; at += boneTexels * 4) {
    if (poses[at] !== facing.none) return model;
  }
  const matrices = Array.from({ length: bones }, (_, bone) =>
    matrixAt(poses, bone * boneTexels * 4),
  );
  for (const { positions, normals, tangents, ...skin } of model.geosets) {
    for (let v = 0; v < positions.length / 3; v++) {
      const whole = blendOf(skin, v, matrices);
      if (!whole) continue;
      move(positions, v * 3, whole, true);
      move(normals, v * 3, whole, false);
      if (tangents) move(tangents, v * 4, whole, false);
    }
  }
  return {
    ...model,
    animation: { ...animation, bones: 0, poses: new Float32Array(), poseFrames: 1 },
  };
}

// The matrix whose three rows are at a place of the poses.
function matrixAt(poses: Float32Array, from: number): mat4 {
  const made = mat4.create();
  for (let i = 0; i < 12; i++) made[(i % 4) * 4 + Math.floor(i / 4)] = poses[from + i] ?? 0;
  return made;
}

// The weighted mean of a vertex's matrices; null for a vertex without weights, which stays put.
function blendOf(
  { bones, weights }: Pick<MapGeoset, "bones" | "weights">,
  vertex: number,
  matrices: mat4[],
): mat4 | null {
  const sum = new Float32Array(16) as mat4;
  let total = 0;
  for (let j = vertex * 4; j < vertex * 4 + 4; j++) {
    const weight = weights[j] ?? 0;
    const matrix = matrices[bones[j] ?? 0];
    if (weight === 0 || !matrix) continue;
    mat4.multiplyScalarAndAdd(sum, sum, matrix, weight);
    total += weight;
  }
  return total > 0 ? mat4.multiplyScalar(sum, sum, 1 / total) : null;
}

function move(list: Float32Array, at: number, matrix: mat4, point: boolean): void {
  const v = vec3.fromValues(list[at] ?? 0, list[at + 1] ?? 0, list[at + 2] ?? 0);
  if (point) vec3.transformMat4(v, v, matrix);
  else {
    const [x = 0, y = 0, z = 0] = v;
    for (let row = 0; row < 3; row++) {
      v[row] = (matrix[row] ?? 0) * x + (matrix[4 + row] ?? 0) * y + (matrix[8 + row] ?? 0) * z;
    }
  }
  list.set(v, at);
}
