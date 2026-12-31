import { expect, it } from "vitest";
import type { MapInfo, MapState } from "../bridge/index.ts";
import { mapAt } from "../bridge/testing.ts";
import { mapFacts } from "./mapFacts.ts";
import { stateOf } from "./testing.ts";

const values = (info: Partial<MapInfo>, state: Partial<MapState> = {}) =>
  mapFacts({ info: mapAt("C:\\Maps\\Arena", info), state: { ...stateOf(1), ...state } }).map(
    ({ value }) => value,
  );

it("says what a map is and which tables the game reads for it", () => {
  const options = {
    dataSet: "Custom",
    dataVersion: "Frozen Throne",
    values: "custom_v1",
    objects: "base",
  };
  expect(values({ expansion: false }, { title: "Troll |cffff0000Arena|r", options })).toEqual([
    "Troll Arena",
    "C:\\Maps\\Arena",
    "Folder, Reign of Chaos (RoC)",
    "Custom",
    "Frozen Throne",
    "From custom_v1",
    "Those in the base tables",
  ]);
});

it("says when its data set is not known", () => {
  expect(values({ archive: true }).slice(2)).toEqual([
    "Archive",
    "Unknown: the map has no war3map.w3i the editor can read",
  ]);
});
