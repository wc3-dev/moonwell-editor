import { describe, expect, it } from "vitest";
import {
  type GraphicsMode,
  type TilesetPlan,
  type TilesetView,
  toolRules,
} from "../../bridge/index.ts";
import {
  addable,
  added,
  moved,
  planOf,
  replaced,
  replacementsIn,
  takenOff,
  usesIn,
} from "./tilesetPlan.ts";

const modesOf = (id: string): GraphicsMode[] => (id === "Fdrt" ? ["hd", "de"] : ["sd", "hd", "de"]);
const tile = (id: string) => ({
  id,
  name: `Name of ${id}`,
  texture: "",
  inMap: false,
  buildable: true,
  modes: modesOf(id),
});
const cliff = (id: string, groundTile: string) => ({ ...tile(id), groundTile });
const view: TilesetView = {
  tileset: "L",
  tiles: [
    { id: "Ldrt", corners: 5 },
    { id: "Lgrs", corners: 3 },
    { id: "Lrok", corners: 0 },
  ],
  cliffs: [{ id: "CLdi", corners: 1 }],
  tilesets: [
    {
      letter: "L",
      name: "Summer",
      tiles: ["Ldrt", "Lgrs", "Lrok", "Lgrd"],
      cliffs: ["CLdi", "CLgr"],
      modes: ["sd", "hd", "de"],
    },
    { letter: "F", name: "Fall", tiles: ["Lgrd", "Fdrt"], cliffs: [], modes: ["hd", "de"] },
  ],
  allTiles: ["Ldrt", "Lgrs", "Lrok", "Lgrd", "Fdrt", "Xdrt"].map(tile),
  allCliffs: [cliff("CLdi", "Ldrt"), cliff("CLgr", "Lgrd")],
};
const plan = planOf(view);

describe("the plan for a tileset", () => {
  it("changes nothing to begin with", () => {
    expect(plan).toEqual({
      tileset: "L",
      tiles: ["Ldrt", "Lgrs", "Lrok"],
      cliffs: ["CLdi"],
      replaceTiles: {},
      replaceCliffs: {},
    } satisfies TilesetPlan);
  });

  it("lists a type once that the map lists twice, with the corners of both", () => {
    const twice = { ...view, tiles: [...view.tiles, { id: "Lrok", corners: 2 }] };
    expect(planOf(twice)).toEqual(plan);
    expect([...usesIn(twice, "tiles")]).toEqual([
      ["Ldrt", 5],
      ["Lgrs", 3],
      ["Lrok", 2],
    ]);
    const without = takenOff(plan, "tiles", "Lrok");
    expect(replacementsIn(without, "tiles", twice)).toEqual([{ from: "Lrok", to: "Ldrt" }]);
  });

  it("moves a type in its list, not past its ends", () => {
    expect(moved(plan, "tiles", 0, 1).tiles).toEqual(["Lgrs", "Ldrt", "Lrok"]);
    expect(moved(plan, "tiles", 2, -1).tiles).toEqual(["Ldrt", "Lrok", "Lgrs"]);
    expect(moved(plan, "tiles", 0, -1)).toBe(plan);
    expect(moved(plan, "tiles", 2, 1)).toBe(plan);
  });

  it("lists a cliff type's tile with it", () => {
    expect(added(plan, "cliffs", "CLgr", view)).toMatchObject({
      cliffs: ["CLdi", "CLgr"],
      tiles: ["Ldrt", "Lgrs", "Lrok", "Lgrd"],
    });
    expect(added(plan, "tiles", "Ldrt", view).tiles).toEqual(plan.tiles);
  });

  it("gives the ground of a type taken off to another, through a second one taken off", () => {
    const once = replaced(takenOff(plan, "tiles", "Lgrs"), "tiles", "Lgrs", "Lrok");
    expect(once.replaceTiles).toEqual({ Lgrs: "Lrok" });
    const twice = takenOff(once, "tiles", "Lrok");
    expect(twice.tiles).toEqual(["Ldrt"]);
    expect(twice.replaceTiles).toEqual({ Lgrs: "Ldrt", Lrok: "Ldrt" });
  });

  it("leaves the ground of a type as it is that is taken off and listed again", () => {
    const without = takenOff(plan, "tiles", "Ldrt");
    expect(without.replaceTiles).toEqual({ Ldrt: "Lgrs" });
    const again = added(without, "tiles", "Ldrt", view);
    expect(again).toEqual({ ...plan, tiles: ["Lgrs", "Lrok", "Ldrt"] });
    // A cliff type brings its tile back too.
    expect(added(without, "cliffs", "CLdi", view).replaceTiles).toEqual({});
    const both = added(plan, "cliffs", "CLgr", view);
    const back = added(takenOff(both, "cliffs", "CLdi"), "cliffs", "CLdi", view);
    expect([back.cliffs, back.replaceCliffs]).toEqual([["CLgr", "CLdi"], {}]);
  });

  it("keeps the last type of a list", () => {
    expect(takenOff(plan, "cliffs", "CLdi")).toBe(plan);
  });

  it("asks what ground gets instead only where some of it has the type", () => {
    const without = takenOff(takenOff(plan, "tiles", "Lgrs"), "tiles", "Lrok");
    expect(replacementsIn(without, "tiles", view)).toEqual([{ from: "Lgrs", to: "Ldrt" }]);
    expect(replacementsIn(added(without, "tiles", "Lgrs", view), "tiles", view)).toEqual([]);
  });

  it("offers no cliff type whose tile there is no room for", () => {
    const cliffs = (tiles: string[]) =>
      addable({ ...plan, tiles }, "cliffs", view).map(({ value }) => value);
    const others = Array.from({ length: toolRules.mostTiles }, (_, at) => `X${at}`);
    expect(cliffs(others.slice(1))).toEqual(["CLgr"]);
    expect(cliffs(others)).toEqual([]);
    expect(cliffs([...others.slice(1), "Lgrd"])).toEqual(["CLgr"]);
  });

  it("offers each type that is not listed once, under the first tileset that has it", () => {
    const offered = (tileset: string) =>
      addable({ ...plan, tileset }, "tiles", view).map(({ value, group }) => [value, group]);
    expect(offered("L")).toEqual([
      ["Lgrd", "Summer"],
      ["Fdrt", "Fall"],
      ["Xdrt", "Others"],
    ]);
    // The tileset that is picked is the first of them.
    expect(offered("F")).toEqual([
      ["Lgrd", "Fall"],
      ["Fdrt", "Fall"],
      ["Xdrt", "Others"],
    ]);
    // What Classic does not have is marked.
    expect(addable(plan, "tiles", view).map(({ badge }) => badge)).toEqual([
      undefined,
      "HD",
      undefined,
    ]);
    expect(addable(plan, "cliffs", view).map(({ value }) => value)).toEqual(["CLgr"]);
  });
});
