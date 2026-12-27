import { describe, expect, it } from "vitest";
import {
  changes,
  globalOf,
  type Moment,
  mostOf,
  numberAt,
  type Track,
  valueAt,
  vectorAt,
} from "./tracks.ts";

const during = (at: number, time = at): Moment => ({
  from: 100,
  to: 200,
  at,
  held: false,
  globals: [40, 0],
  time,
});

/** Keys of one number each, as `[frame, value]`. */
const keyed = (line: number, ...keys: [number, number][]): Track => ({
  LineType: line,
  Keys: keys.map(([Frame, value]) => ({
    Frame,
    Vector: [value],
    InTan: [value],
    OutTan: [value],
  })),
});

describe("valueAt", () => {
  it("goes evenly between the two keys around it, or keeps the one before when it is stepped", () => {
    expect(valueAt(keyed(1, [100, 0], [200, 10]), during(130))).toEqual([3]);
    expect(valueAt(keyed(0, [100, 0], [200, 10]), during(130))).toEqual([0]);
  });

  it("bends with the keys' tangents", () => {
    const [bezier] = valueAt(keyed(3, [100, 0], [200, 10]), during(150)) ?? [];
    expect(bezier).toBeCloseTo(5, 6);
    const hermite: Track = {
      LineType: 2,
      Keys: [
        { Frame: 100, Vector: [0], InTan: [0], OutTan: [8] },
        { Frame: 200, Vector: [0], InTan: [0], OutTan: [0] },
      ],
    };
    expect(valueAt(hermite, during(150))?.[0]).toBeCloseTo(1, 6);
  });

  it("reads only the keys of its sequence, the nearest one before the first and after the last", () => {
    const track = keyed(1, [0, 99], [120, 1], [180, 2], [300, 77]);
    expect(valueAt(track, during(100))).toEqual([1]);
    expect(valueAt(track, during(199))).toEqual([2]);
    expect(valueAt(keyed(1, [0, 99], [300, 77]), during(150))).toBeNull();
    expect(valueAt(undefined, during(150))).toBeNull();
  });

  it("goes round by itself on a global sequence", () => {
    const track = { ...keyed(1, [0, 0], [40, 40]), GlobalSeqId: 0 };
    expect(valueAt(track, during(150, 50))?.[0]).toBeCloseTo(10, 6);
    expect(valueAt({ ...track, GlobalSeqId: 1 }, during(150, 50))).toEqual([0]);
  });

  it("has the one value of a global sequence that never goes on, whatever frame its key is at", () => {
    const track = { ...keyed(1, [1233, 7]), GlobalSeqId: 1 };
    expect(valueAt(track, during(150, 50))).toEqual([7]);
    expect(changes(track, during(150, 50))).toBe(false);
  });

  it("turns the short way round between two turns", () => {
    const half = Math.SQRT1_2;
    const track: Track = {
      LineType: 1,
      Keys: [
        { Frame: 100, Vector: [0, 0, 0, 1] },
        { Frame: 200, Vector: [0, 0, half, half] },
      ],
    };
    const [, , z = 0, w = 0] = valueAt(track, during(150)) ?? [];
    expect(2 * Math.atan2(z, w)).toBeCloseTo(Math.PI / 4, 5);
  });

  it("takes no notice of a turn's tangents that are nothing", () => {
    const half = Math.SQRT1_2;
    const none = [0, 0, 0, 0];
    const quarter = [0, 0, half, half];
    const turned = (LineType: number, from: object, to: object) => {
      const key = (Frame: number, more: object) => ({ Frame, Vector: quarter, ...more });
      const [, , z = 0, w = 0] =
        valueAt({ LineType, Keys: [key(100, from), key(200, to)] }, during(150)) ?? [];
      return [Math.hypot(z, w), (Math.atan2(z, w) * 360) / Math.PI];
    };
    const still = [expect.closeTo(1, 5), expect.closeTo(90, 3)];
    for (const line of [2, 3]) {
      expect(turned(line, { OutTan: none }, { InTan: none })).toEqual(still);
      // Of two of which one is nothing the other counts, and a longer one is no larger.
      const [size, angle] = turned(line, { OutTan: [0, 0, 0, 5] }, { InTan: none });
      expect(size).toBeCloseTo(1, 5);
      expect(angle).toBeCloseTo(67.5, 3);
    }
  });
});

describe("numberAt and vectorAt", () => {
  it("give a value that is not keyed as it is, and the fallback where there is none", () => {
    expect(numberAt(0.25, during(150), 1)).toBe(0.25);
    expect(numberAt(undefined, during(150), 1)).toBe(1);
    expect(numberAt(keyed(1, [100, 0], [200, 1]), during(150), 1)).toBeCloseTo(0.5, 6);
    expect(vectorAt(new Float32Array([1, 0.5, 0]), during(150), [1, 1, 1])).toEqual([1, 0.5, 0]);
    expect(vectorAt(undefined, during(150), [1, 1, 1])).toEqual([1, 1, 1]);
  });
});

describe("mostOf", () => {
  it("is the most of the keys of its sequence, and of what bends a curve", () => {
    expect(mostOf(0.25, during(150), 1)).toBe(0.25);
    expect(mostOf(undefined, during(150), 1)).toBe(1);
    expect(mostOf(keyed(1, [0, 9], [110, 0], [150, 3], [190, 1], [300, 9]), during(150), 1)).toBe(
      3,
    );
    const held = { ...during(200), held: true };
    expect(mostOf(keyed(1, [100, 3], [200, 1]), held, 1)).toBe(1);
    const bent = keyed(3, [100, 0], [200, 0.5]);
    const Keys = bent.Keys.map((key) => ({ ...key, OutTan: [2] }));
    expect(mostOf({ ...bent, Keys }, during(150), 1)).toBe(2);
  });
});

describe("changes", () => {
  it("tells a value that moves while its sequence plays", () => {
    expect(changes(keyed(1, [100, 0], [200, 1]), during(100))).toBe(true);
    expect(changes(keyed(1, [100, 1], [200, 1]), during(100))).toBe(false);
    expect(changes(keyed(1, [0, 0], [150, 1], [300, 2]), during(100))).toBe(false);
    expect(changes(3, during(100))).toBe(false);
  });

  it("names the global sequence a value goes by", () => {
    expect(globalOf({ ...keyed(1, [0, 0]), GlobalSeqId: 1 })).toBe(1);
    expect(globalOf(keyed(1, [0, 0]))).toBeNull();
    expect(globalOf(2)).toBeNull();
  });
});
