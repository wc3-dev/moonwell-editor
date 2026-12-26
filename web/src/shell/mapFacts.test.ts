import { expect, it } from "vitest";
import { mapAt } from "../bridge/testing.ts";
import { mapFacts } from "./mapFacts.ts";

const values = (more: object) => mapFacts(mapAt("C:\\Maps\\Arena", more)).map(({ value }) => value);

it("says what a map is and which tables the game reads for it", () => {
  const options = {
    dataSet: "Custom",
    dataVersion: "Frozen Throne",
    values: "custom_v1",
    objects: "base",
  };
  expect(values({ title: "Troll |cffff0000Arena|r", expansion: false, options })).toEqual([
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
