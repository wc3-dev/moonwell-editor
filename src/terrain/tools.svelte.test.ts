import { describe, expect, it } from "vitest";
import type { GroundTile, Palette } from "../bridge/index.ts";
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

describe("the tools", () => {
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
    expect([tools.brushes, tools.tool, tools.stroke(false)]).toEqual([null, null, null]);
  });

  it("with brushes come one group after the other", () => {
    const tools = new Tools(() => null);
    const next = () => {
      tools.group = tools.nextBrushes;
      return tools.group;
    };
    expect([next(), next(), next(), next()]).toEqual(["ground", "cliffs", "water", "ground"]);
    tools.group = "regions";
    expect(next()).toBe("ground");
  });

  it("give the ground the tile chosen only where they are to", () => {
    const palette: Palette = {
      tiles: [tile("Lgrs", false), tile("Ldrt", true), tile("Lrok", true)],
      cliffs: [cliff],
    };
    const tools = new Tools(() => palette);
    tools.group = "ground";
    // The map's first, until another is chosen.
    expect(tools.stroke(false)).toMatchObject({ tool: "paint", tile: "Ldrt" });
    tools.useTile("Lgrs");
    expect(tools.stroke(false)?.tile).toBe("Lgrs");
    tools.take("raise");
    expect(tools.stroke(false)?.tile).toBeNull();
    tools.alsoTile = true;
    expect(tools.stroke(true)).toMatchObject({ tool: "lower", tile: "Lgrs" });
    tools.take("blight");
    expect(tools.stroke(false)?.tile).toBeNull();
  });

  it("name only a cliff type that the map has", () => {
    let cliffs = [cliff, cliff];
    const tools = new Tools(() => ({ tiles: [], cliffs }));
    tools.useCliffType(1);
    expect(tools.cliffType).toBe(1);
    cliffs = [cliff];
    expect(new Tools(() => ({ tiles: [], cliffs })).cliffType).toBe(0);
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
