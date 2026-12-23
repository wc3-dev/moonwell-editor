import { expect, it } from "vitest";
import { allLayers, type Layers } from "../mapView/index.ts";
import { kindSwitched, nextGrid, nextPathing, switched } from "./layers.ts";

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
});

it("a layer or a kind of thing is switched off and on again, the others left as they are", () => {
  const dry = switched(allLayers, "water");
  expect(dry).toEqual({ ...allLayers, water: false });
  expect(switched(dry, "water")).toEqual(allLayers);

  const bare = kindSwitched(allLayers, "doodad");
  expect([...bare.kinds]).not.toContain("doodad");
  expect(bare.kinds.size).toBe(allLayers.kinds.size - 1);
  expect(kindSwitched(bare, "doodad")).toEqual(allLayers);
});
