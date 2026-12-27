import { describe, expect, it } from "vitest";
import type { GivenValue, ParameterView } from "../bridge/index.ts";
import { spotsOfFunction, spotsOfValue } from "./spots.ts";
import { functionOf, parameterOf } from "./testing.ts";

const typed = (path: string, value: string): ParameterView =>
  parameterOf(path, { kind: "value", value, typed: value });
const named = (path: string, value: string): ParameterView =>
  parameterOf(path, { kind: "variable", value });
const center = parameterOf("0/p3", {
  kind: "function",
  value: "GetRectCenter",
  function: functionOf("0/p3", "Center", { parameters: [named("0/p3/p0", "gg_rct_Spawn")] }),
});

describe("what a function shows on the map", () => {
  const player = parameterOf("0/p2", { kind: "preset", value: "Player01" });
  const create = (...parameters: ParameterView[]) =>
    spotsOfFunction(functionOf("0", "Create", { name: "CreateNUnitsAtLoc", parameters }));

  it("is what it names, and what it would put there, in whatever order its sentence has them", () => {
    const all = [typed("0/p0", "3"), typed("0/p1", "hfoo"), player, center, typed("0/p4", "90")];
    const ghost = { kind: "unit", typeId: "hfoo", owner: 1, count: 3, facing: 90 };
    const spots = {
      names: ["gg_rct_Spawn"],
      spots: [],
      ghosts: [{ ...ghost, at: { script: "gg_rct_Spawn" } }],
    };
    expect(create(...all)).toEqual(spots);
    expect(create(...all.toReversed())).toEqual(spots);
  });

  it("is nothing that only the game knows", () => {
    const kind = parameterOf("0/p1", { kind: "variable", value: "Kind" });
    expect(create(typed("0/p0", "3"), kind, player, center).ghosts).toEqual([]);
    const spot = parameterOf("0/p3", { kind: "variable", value: "Spot" });
    const shown = create(typed("0/p0", "3"), typed("0/p1", "hfoo"), player, spot);
    expect(shown).toEqual({ names: [], spots: [], ghosts: [] });
  });
});

describe("what a value shows on the map", () => {
  const number = (value: string): GivenValue => ({ kind: "value", value, inside: null });

  it("is the point it says", () => {
    const point: GivenValue = {
      kind: "function",
      value: "Location",
      inside: [number("512.00"), number("-64.5")],
    };
    expect(spotsOfValue(point).spots).toEqual([{ x: 512, y: -64.5 }]);
    expect(spotsOfValue({ ...point, inside: [number("512"), null] }).spots).toEqual([]);
    expect(spotsOfValue(null)).toEqual({ names: [], spots: [], ghosts: [] });
  });
});
