import { beforeEach, describe, expect, it } from "vitest";
import type { GroundTile, Palette } from "../bridge/index.ts";
import { useFolder } from "../settings/testing.ts";
import { Tools } from "./tools.svelte.ts";

const tile = (id: string, inMap: boolean): GroundTile => ({
  id,
  name: id,
  texture: "",
  inMap,
  buildable: true,
  modes: [],
});
const cliff = { id: "CLdi", name: "", texture: "", groundTile: "", modes: [] };

const plain = { ctrlKey: false, shiftKey: false };

describe("the tools", () => {
  beforeEach(() => useFolder());

  it("have each group with brushes keep the one it had last", () => {
    const tools = new Tools(() => null);
    expect(tools.tool).toBeNull();
    tools.group = "ground";
    expect(tools.tool).toBe("paint");
    tools.take("raise");
    tools.group = "cliffs";
    expect(tools.tool).toBe("cliffUp");
    tools.group = "ground";
    expect(tools.tool).toBe("raise");
    tools.group = "select";
    expect([tools.brushes, tools.tool, tools.stroke(plain)]).toEqual([null, null, null]);
  });

  it("know the group with brushes that was in hand last", () => {
    const tools = new Tools(() => null);
    expect(tools.lastBrushes).toBe("ground");
    for (const group of ["cliffs", "water", "regions", "select"] as const) tools.group = group;
    expect(tools.lastBrushes).toBe("water");
  });

  it("that choose things are Select and those with a gizmo", () => {
    const tools = new Tools(() => null);
    const all = ["select", "move", "rotate", "scale", "selectArea", "place"] as const;
    const has = all.map((group) => {
      tools.group = group;
      return [tools.selects, tools.gizmo];
    });
    expect(has).toEqual([
      [true, null],
      [true, "move"],
      [true, "rotate"],
      [true, "scale"],
      [false, null],
      [false, null],
    ]);
  });

  it("have a true circle for a round brush, and World Editor's by a setting, but one square", () => {
    const tools = new Tools(() => null);
    tools.group = "ground";
    tools.take("blight");
    const shape = () => tools.stroke(plain)?.brush.shape;
    expect([tools.brush.shape, shape()]).toEqual(["circle", "circle"]);
    useFolder({ settings: '{ "terrain.worldEditorCircle": true }' });
    expect([tools.brush.shape, shape()]).toEqual(["worldEditorCircle", "worldEditorCircle"]);
    // It is still the round one that the shelf shows.
    expect(tools.shape).toBe("circle");
    tools.shape = "square";
    expect(shape()).toBe("square");
  });

  it("give the ground the tile chosen only where they are to", () => {
    const palette: Palette = {
      tiles: [tile("Lgrs", false), tile("Ldrt", true), tile("Lrok", true)],
      cliffs: [cliff],
    };
    const tools = new Tools(() => palette);
    tools.group = "ground";
    // The map's first, until another is chosen.
    expect(tools.stroke(plain)).toMatchObject({ tool: "paint", tile: "Ldrt" });
    tools.useTile("Lgrs");
    expect(tools.stroke(plain)?.tile).toBe("Lgrs");
    tools.take("raise");
    expect(tools.stroke(plain)?.tile).toBeNull();
    tools.alsoTile = true;
    expect(tools.stroke({ ...plain, ctrlKey: true })).toMatchObject({
      tool: "lower",
      tile: "Lgrs",
    });
    tools.take("blight");
    expect(tools.stroke(plain)?.tile).toBeNull();
  });

  it("do the opposite when they are turned round, until another is taken", () => {
    const tools = new Tools(() => null);
    tools.group = "ground";
    tools.take("raise");
    tools.turned = true;
    expect([tools.offered, tools.tool, tools.stroke(plain)?.tool]).toEqual([
      ...["raise", "lower", "lower"],
    ]);
    expect(tools.stroke({ ...plain, ctrlKey: true })?.tool).toBe("raise");
    tools.take("smooth");
    expect(tools.tool).toBe("smooth");
    tools.turned = true;
    tools.group = "cliffs";
    tools.group = "ground";
    expect(tools.tool).toBe("smooth");
  });

  it("make the brush stronger only where that counts, and no more than it can be", () => {
    const tools = new Tools(() => null);
    expect(tools.hasStrength).toBe(false);
    tools.group = "ground";
    expect(tools.hasStrength).toBe(false);
    tools.take("raise");
    expect(tools.hasStrength).toBe(true);
    tools.strengthen(1);
    expect(tools.strength).toBe(1.25);
    tools.strengthen(-9);
    expect(tools.strength).toBe(0.25);
    tools.strengthen(99);
    expect(tools.strength).toBe(4);
  });

  it("name only a cliff type that the map has", () => {
    let cliffs = [cliff, cliff];
    const tools = new Tools(() => ({ tiles: [], cliffs }));
    tools.useCliffType(1);
    expect(tools.cliffType).toBe(1);
    cliffs = [cliff];
    expect(new Tools(() => ({ tiles: [], cliffs })).cliffType).toBe(0);
  });

  it("keep the cliff type that was picked when the map lists its types in another order", () => {
    const cliffs = [cliff, { ...cliff, id: "CLgr" }];
    let palette: Palette | null = $state.raw({ tiles: [], cliffs });
    const tools = new Tools(() => palette);
    tools.useCliffType(1);
    const type = () => palette?.cliffs[tools.cliffType]?.id;
    palette = { tiles: [], cliffs: cliffs.toReversed() };
    expect(type()).toBe("CLgr");
    // It is the first in a map that does not list it, but for one that does again.
    palette = { tiles: [], cliffs: [cliff] };
    expect(type()).toBe("CLdi");
    palette = { tiles: [], cliffs };
    expect(type()).toBe("CLgr");
    // Which one that is, is not known yet.
    tools.group = "cliffs";
    expect(tools.stroke(plain)?.cliffType).toBe(1);
    palette = null;
    expect(tools.stroke(plain)).toBeNull();
  });

  it("keep the player for new units when more is placed of what has none", () => {
    const tools = new Tools(() => null);
    tools.placing = { kind: "unit", typeId: "hfoo", owner: 4 };
    tools.placeLike({ kind: "doodad", typeId: "LTlt", owner: -1 });
    expect(tools.placing).toEqual({ kind: "doodad", typeId: "LTlt", owner: 4 });
    tools.placeLike({ kind: "unit", typeId: "hfoo", owner: 0 });
    expect(tools.placing.owner).toBe(0);
  });

  it("forget the type to place in another map, but not that it is a start location", () => {
    const tools = new Tools(() => null);
    tools.placing = { kind: "unit", typeId: "h000", owner: 2 };
    tools.forgetMap();
    expect(tools.placing).toEqual({ kind: "unit", typeId: "", owner: 2 });
    tools.placing = { kind: "startLocation", typeId: "sloc", owner: 2 };
    tools.forgetMap();
    expect(tools.placing.typeId).toBe("sloc");
  });
});
