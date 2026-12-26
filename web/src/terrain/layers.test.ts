import { expect, it } from "vitest";
import { allLayers, type Layers } from "../mapView/index.ts";
import {
  kindsSwitched,
  navalSwitched,
  nextGrid,
  nextPathing,
  nextTerrain,
  switched,
} from "./layers.ts";

/** What the map shows after each of so many turns. */
function turns(count: number, next: (layers: Layers) => Layers): Layers[] {
  const all = [allLayers];
  for (let turn = 0; turn < count; turn++) all.push(next(all[turn] ?? allLayers));
  return all.slice(1);
}

it("the grid and the pathing come in turn, and round again", () => {
  const grids = turns(4, nextGrid).map(({ grid }) => grid);
  expect(grids).toEqual(["large", "medium", "small", "none"]);
  const pathings = turns(3, nextPathing).map(({ pathing }) => pathing);
  expect(pathings).toEqual(["ground", "naval", "none"]);
  const grounds = turns(3, nextTerrain).map(({ terrain, wireframe }) => [terrain, wireframe]);
  expect(grounds).toEqual([
    [true, true],
    [false, false],
    [true, false],
  ]);
});

it("the pathing of ships comes at once, also in place of the ground's", () => {
  const ground = nextPathing(allLayers);
  expect(navalSwitched(ground).pathing).toBe("naval");
  expect(navalSwitched(navalSwitched(ground)).pathing).toBe("none");
});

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
