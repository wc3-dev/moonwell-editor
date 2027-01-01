import { mat4 } from "gl-matrix";
import { describe, expect, it } from "vitest";
import { instanceFloats } from "./batches.ts";
import { ballsOf, castingPlanes, modelReach, planesOf, reliefReach, seen } from "./culling.ts";

/** Instance data for copies at these places, unscaled. */
function copies(places: [number, number, number][]): Float32Array {
  const out = new Float32Array(places.length * instanceFloats);
  places.forEach(([x, y, z], index) => {
    out.set(mat4.fromTranslation(mat4.create(), [x, y, z]), index * instanceFloats);
    out[index * instanceFloats + 22] = index + 1;
  });
  return out;
}

// Looking straight down from 1000 above the origin, 60 degrees across.
const look = mat4.lookAt(mat4.create(), [0, 0, 1000], [0, 0, 0], [0, 1, 0]);
const projection = mat4.perspective(mat4.create(), Math.PI / 3, 1, 1, 5000);
const sides = planesOf(mat4.multiply(mat4.create(), projection, look));

/** Which of the copies are between planes, the view's unless others are given, of a model that reaches so far. */
const seenOf = (instances: Float32Array, reach: number, between = sides): number[] => {
  const count = instances.length / instanceFloats;
  const kept = new Uint32Array(count);
  return [...kept.subarray(0, seen(ballsOf(instances, count, reach), between, kept))];
};

describe("seen", () => {
  it("sees no copy that is a hole", () => {
    const instances = copies([
      [0, 0, 0],
      [0, 0, 0],
    ]);
    instances.fill(Number.NaN, 0, instanceFloats);
    expect(seenOf(instances, 200)).toEqual([1]);
  });

  it("keeps the copies in view and those within reach of its edge, in order", () => {
    const places: [number, number, number][] = [
      [0, 0, 0],
      [5000, 0, 0],
      [400, 0, 0],
      [-700, 0, 0],
    ];
    expect(seenOf(copies(places), 200)).toEqual([0, 2, 3]);
  });

  it("counts a scaled copy's reach as scaled", () => {
    const instances = copies([[800, 0, 0]]);
    expect(seenOf(instances, 100)).toEqual([]);
    instances.set(
      mat4.fromRotationTranslationScale(mat4.create(), [0, 0, 0, 1], [800, 0, 0], [4, 1, 1]),
    );
    expect(seenOf(instances, 100)).toEqual([0]);
  });
});

describe("castingPlanes", () => {
  const ground = [0, 0, 1, 0];
  /** What casts on what the view sees of the ground at 0 and over it, with the sun half-way up in the east. */
  const casting = (margin = 0) =>
    castingPlanes(
      Float32Array.from([...sides, ...ground]),
      [Math.SQRT1_2, 0, Math.SQRT1_2],
      margin,
    );

  it("keeps what stands toward the sun from something in view, and nothing that only the sun sees", () => {
    const places: [number, number, number][] = [
      [0, 0, 0],
      // Out of view to the east: the shadow of the high one falls into it, that of the low one does not reach it.
      [1500, 0, 1000],
      [1500, 0, 200],
      // To the west it falls away from it, and to the north beside it.
      [-800, 0, 100],
      [0, 800, 300],
      // Over the camera.
      [1200, 0, 1200],
    ];
    expect(seenOf(copies(places), 1, casting())).toEqual([0, 1, 5]);
  });

  it("keeps what is a margin further out", () => {
    const beside = copies([[0, 620, 0]]);
    expect(seenOf(beside, 1, casting())).toEqual([]);
    expect(seenOf(beside, 1, casting(100))).toEqual([0]);
  });

  it("leaves out nothing whose shadow falls on a point in view", () => {
    let random = 1;
    const next = () => {
      random = (random * 16807) % 2147483647;
      return random / 2147483647;
    };
    const planes = casting();
    for (let turn = 0; turn < 500; turn++) {
      const at: [number, number, number] = [next() * 1200 - 600, next() * 1200 - 600, next() * 900];
      if (seenOf(copies([at]), 0.01).length === 0) continue;
      const way = next() * 3000;
      const caster = copies([[at[0] + way, at[1], at[2] + way]]);
      expect(seenOf(caster, 0.1, planes)).toEqual([0]);
    }
  });
});

describe("ballsOf", () => {
  it("has each copy's place", () => {
    const places = copies([
      [1, 2, 3],
      [4, 5, 6],
    ]);
    expect([...ballsOf(places, 2, 10)]).toEqual([1, 2, 3, 10, 4, 5, 6, 10]);
  });

  it("counts particles as large on a small copy as on any other", () => {
    const radii = (scale: number, emitted: number) => {
      const instances = copies([[0, 0, 0]]);
      instances.set(mat4.fromScaling(mat4.create(), [scale, scale, scale]));
      return [...ballsOf(instances, 1, 100, emitted).subarray(3)];
    };
    expect([radii(0.25, 0), radii(0.25, 60), radii(0.25, 10), radii(2, 60)]).toEqual([
      [25],
      [60],
      [25],
      [200],
    ]);
  });
});

describe("modelReach", () => {
  const positions = [new Float32Array([100, 0, 0, 0, 50, 0])];

  it("is the farthest vertex from the model's origin, a little more", () => {
    const reach = modelReach(positions, { poses: new Float32Array(), boneTexels: 3 });
    expect(reach).toBeGreaterThanOrEqual(100);
    expect(reach).toBeLessThan(150);
  });

  it("adds the farthest any bone moves in its animation (a bird circling far from its origin)", () => {
    const poses = new Float32Array(2 * 12);
    poses.set([1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0]);
    poses.set([1, 0, 0, 500, 0, 1, 0, 0, 0, 0, 1, 0], 12);
    expect(modelReach(positions, { poses, boneTexels: 3 })).toBeGreaterThanOrEqual(600);
  });

  it("counts how much larger a bone makes it, but never less than it is by itself", () => {
    const sized = (size: number) => {
      const poses = new Float32Array([size, 0, 0, 10, 0, 1, 0, 0, 0, 0, 1, 0]);
      return modelReach(positions, { poses, boneTexels: 3 });
    };
    expect(sized(4)).toBeGreaterThanOrEqual(410);
    expect(sized(4)).toBeLessThan(450);
    expect(sized(0)).toBeGreaterThanOrEqual(100);
  });
});

describe("reliefReach", () => {
  it("is the ground's greatest height either way, which a cliff stands on beyond its copy's place", () => {
    expect(reliefReach(new Float32Array([-300, 50, 2000]))).toBe(2000);
    expect(reliefReach(new Float32Array([-3000, 50]))).toBe(3000);
  });
});
