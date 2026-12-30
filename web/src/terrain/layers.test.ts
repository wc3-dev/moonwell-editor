import { expect, it } from "vitest";
import { allLayers } from "../mapView/index.ts";
import { kindsSwitched, switched } from "./layers.ts";

it("a layer or a kind of thing is switched off and on again, the others left as they are", () => {
  const dry = switched(allLayers, "water");
  expect(dry).toEqual({ ...allLayers, water: false });
  expect(switched(dry, "water")).toEqual(allLayers);

  const bare = kindsSwitched(allLayers, "doodad");
  expect([...bare.kinds]).not.toContain("doodad");
  expect(bare.kinds.size).toBe(allLayers.kinds.size - 1);
  expect(kindsSwitched(bare, "doodad")).toEqual(allLayers);
});

it("kinds of things that are switched together go while any of them shows", () => {
  const bare = kindsSwitched(allLayers, "doodad");
  const none = kindsSwitched(bare, "doodad", "destructable");
  expect([...none.kinds]).toEqual(["unit", "item", "startLocation"]);
  expect(kindsSwitched(none, "doodad", "destructable")).toEqual(allLayers);
});
