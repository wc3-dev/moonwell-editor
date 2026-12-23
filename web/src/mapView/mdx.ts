/**
 * Helpers for the game's MDX models once war3-model has parsed them: skins, tangents and poses. The models are all
 * version 1800; wc3-dev's fork of war3-model reads its cameras, lights and skins.
 */

/** The parts of a parsed geoset (war3-model's) that `skinGeosets` reads and sets. */
export type Skinnable = {
  Vertices: ArrayLike<number>;
  Normals: ArrayLike<number>;
  VertexGroup: ArrayLike<number>;
  Groups: readonly (readonly number[])[];
  SkinWeights?: Uint8Array;
  Tangents?: Float32Array;
};

/**
 * Turns each bone number of the geosets' skins from the geoset's own list of bones (its matrix groups) into the model's.
 * When any geoset has a skin, war3-model draws every geoset of the model as HD, so a geoset without one (a Classic part
 * in an HD model) gets one made from its vertex groups, and tangents when it has none. Returns whether the model has
 * skins.
 */
export function skinGeosets(geosets: Skinnable[]): boolean {
  geosets.forEach((geoset) => {
    const skin = geoset.SkinWeights;
    if (!skin || skin.length !== (geoset.Vertices.length / 3) * 8) return;
    const turned = new Uint8Array(skin);
    for (let i = 0; i < turned.length; i += 8) {
      for (let j = 0; j < 4; j++) {
        const bone = geoset.Groups[turned[i + j] ?? 0]?.[0];
        if (bone !== undefined) turned[i + j] = Math.min(255, bone);
      }
    }
    geoset.SkinWeights = turned;
  });
  if (!geosets.some((geoset) => geoset.SkinWeights?.length)) return false;
  for (const geoset of geosets) {
    const count = geoset.Vertices.length / 3;
    if (geoset.SkinWeights?.length !== count * 8) geoset.SkinWeights = groupSkin(geoset, count);
    if (geoset.Tangents?.length !== count * 4) geoset.Tangents = tangents(geoset.Normals, count);
  }
  return true;
}

/** A skin from a Classic geoset's vertex groups: up to four of the group's bones, weighted alike. */
export function groupSkin(geoset: Skinnable, count: number): Uint8Array {
  const skin = new Uint8Array(count * 8);
  for (let v = 0; v < count; v++) {
    const bones = (geoset.Groups[geoset.VertexGroup[v] ?? 0] ?? [0]).slice(0, 4);
    const share = Math.floor(255 / bones.length);
    bones.forEach((bone, j) => {
      skin[v * 8 + j] = Math.min(255, bone);
      skin[v * 8 + 4 + j] = j === 0 ? 255 - share * (bones.length - 1) : share;
    });
  }
  return skin;
}

/** A tangent across each normal, for a geoset that has none: the HD shader needs one to light it. */
function tangents(normals: ArrayLike<number>, count: number): Float32Array {
  const out = new Float32Array(count * 4);
  for (let v = 0; v < count; v++) {
    const x = normals[v * 3] ?? 0;
    // The axis least along the normal, so the shader can bend it square to the normal.
    const along = Math.abs(x) < 0.9;
    out.set(along ? [1, 0, 0, 1] : [0, 1, 0, 1], v * 4);
  }
  return out;
}

const identity = [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1];

/**
 * A point (w 1) or direction (w 0) of a vertex moved by the weighted sum of its bones' matrices, as the HD shader moves
 * it: `skin` has 8 numbers a vertex, its four bones then their weights out of 255, and `matrix` gives a bone's (16
 * numbers in columns; a bone without one counts as not moved). Null for a vertex without weights, which stays put.
 */
export function skinned(
  skin: ArrayLike<number>,
  vertex: number,
  matrix: (bone: number) => ArrayLike<number> | undefined,
  [x, y, z, w]: readonly [number, number, number, number],
): [number, number, number] | null {
  let total = 0;
  let sx = 0;
  let sy = 0;
  let sz = 0;
  for (let j = 0; j < 4; j++) {
    const weight = (skin[vertex * 8 + 4 + j] ?? 0) / 255;
    if (weight === 0) continue;
    const m = matrix(skin[vertex * 8 + j] ?? 0) ?? identity;
    const at = (i: number) => m[i] ?? 0;
    total += weight;
    sx += weight * (at(0) * x + at(4) * y + at(8) * z + at(12) * w);
    sy += weight * (at(1) * x + at(5) * y + at(9) * z + at(13) * w);
    sz += weight * (at(2) * x + at(6) * y + at(10) * z + at(14) * w);
  }
  return total > 0 ? [sx / total, sy / total, sz / total] : null;
}

/** The animation a model stands in: the first whose name starts with "Stand", else the first; -1 when there are none. */
export function standSequence(names: readonly string[]): number {
  if (names.length === 0) return -1;
  const stand = names.findIndex((name) => name.trim().toLowerCase().startsWith("stand"));
  return Math.max(stand, 0);
}
