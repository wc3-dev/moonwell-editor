import { describe, expect, it } from "vitest";
import { coverOf, DepthTrial, finestAhead } from "./ahead.ts";
import type { Drawn } from "./modelPass.ts";

/** A geoset of so many squares of 10 by 10 on the ground, one beside the other from the model's place on. */
const squares = (many: number, twoSided = true) => {
  const corners = Array.from({ length: many }, (_, k) => [
    ...[k * 10, 0, 0, k * 10 + 10, 0, 0],
    ...[k * 10, 10, 0, k * 10 + 10, 10, 0],
  ]);
  const indices = Array.from({ length: many }, (_, k) => [0, 1, 2, 1, 3, 2].map((c) => k * 4 + c));
  return {
    geoset: { positions: Float32Array.from(corners.flat()), indices: indices.flat() },
    layers: [{ layer: { twoSided } }],
  } as unknown as Drawn;
};

describe("coverOf", () => {
  it("has half of what shows from both sides face the eye, and a quarter of what does not", () => {
    expect(coverOf([squares(1)], Math.hypot(10, 0))).toEqual({ surface: 50, grain: 2 / 50 });
    expect(coverOf([squares(1, false)], 10).surface).toBe(25);
  });

  it("takes a model for as large as its bones make it", () => {
    expect(coverOf([squares(1)], 100).surface).toBe(5000);
  });

  it("tells the size of many triangles by some of them", () => {
    const many = coverOf([squares(1000)], 10000);
    expect(many.surface).toBeGreaterThan(50000 * 0.95);
    expect(many.surface).toBeLessThan(50000 * 1.1);
  });

  it("never draws a model ahead that has nothing to draw", () => {
    expect(coverOf([], 100)).toEqual({ surface: 0, grain: Number.POSITIVE_INFINITY });
  });
});

describe("finestAhead", () => {
  const seen = (count: number, grain: number) => ({
    loaded: { cover: { surface: 100, grain } },
    room: { count },
  });
  /** A view of 100 pixels in which a unit is half a pixel high: 400 units cover it once. */
  const view = { unit: 0.5, pixels: 100 };

  it("is worth it only where much covers the view many times over", () => {
    expect(finestAhead([seen(10, 0.01), seen(15, 0.02)], view)).toBe(0);
    expect(finestAhead([seen(10, 0.01), seen(17, 0.02)], view)).toBe(0.25);
  });

  it("leaves out the models whose triangles are smaller than a pixel", () => {
    expect(finestAhead([seen(10, 0.01), seen(1000, 0.26)], view)).toBe(0);
  });
});

describe("DepthTrial", () => {
  /** A card that tells after a while whether anything was drawn. */
  const card = (drawn: boolean) => {
    const state = { told: false, deleted: 0 };
    const gl = {
      ...{ QUERY_RESULT: "result", QUERY_RESULT_AVAILABLE: "available" },
      ...{ createQuery: () => ({}), beginQuery: () => {}, endQuery: () => {} },
      deleteQuery: (query: unknown) => {
        if (query) state.deleted++;
      },
      getQueryParameter: (_: unknown, what: string) => (what === "result" ? drawn : state.told),
    };
    return { trial: new DepthTrial(gl as unknown as WebGL2RenderingContext), state };
  };

  it.each([
    [false, "same"],
    [true, "other"],
  ])("goes by whether the card drew anything nearer: %s", (drawn, result) => {
    const { trial, state } = card(drawn);
    expect(trial.result).toBe("untried");
    trial.by(() => {});
    expect(trial.result).toBe("open");
    state.told = true;
    expect(trial.result).toBe(result);
    expect(trial.result).toBe(result);
    expect(state.deleted).toBe(1);
  });
});
