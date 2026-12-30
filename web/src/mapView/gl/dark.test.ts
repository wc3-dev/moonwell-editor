import { describe, expect, it } from "vitest";
import { darkCells } from "./dark.ts";

describe("darkCells", () => {
  // Three tiles across and one up: twelve cells by four, two bytes each.
  const cells = (tiles: number[], shadow: number[] = []) => {
    const shadows = new Uint8Array(48);
    for (const at of shadow) shadows[at] = 255;
    const terrain = { columns: 4, rows: 2, tiles: Uint8Array.from(tiles), shadows };
    const { across, down, cells: bytes } = darkCells(terrain, true);
    expect([across, down]).toEqual([12, 4]);
    const row = (channel: number, y: number) =>
      Array.from({ length: 12 }, (_, x) => (bytes[(y * 12 + x) * 2 + channel] ? "#" : ".")).join(
        "",
      );
    return { shadow: (y: number) => row(0, y), dark: (y: number) => row(1, y) };
  };

  it("keeps the baked shadows in the first byte", () => {
    const map = cells([1, 1, 1], [0, 12 + 11]);
    expect(map.shadow(0)).toBe("#...........");
    expect(map.shadow(1)).toBe("...........#");
    expect(map.dark(0)).toBe("............");
  });

  it("makes a dark tile's cells dark and those beside it", () => {
    const map = cells([1, 3, 1]);
    for (const y of [0, 3]) expect(map.dark(y)).toBe("...######...");
    expect(map.shadow(0)).toBe("............");
  });

  it("gives the cells that meet between blocks of four tiles their mean", () => {
    // Eight tiles by eight, a shadow at the corner of the bottom left block, and one along the top left one's side.
    const shadows = new Uint8Array(32 * 32);
    shadows[15 * 32 + 15] = 255;
    shadows[20 * 32 + 16] = 255;
    const terrain = { columns: 9, rows: 9, tiles: new Uint8Array(64), shadows };
    const { cells: bytes } = darkCells(terrain, true);
    const at = (x: number, y: number) => bytes[(y * 32 + x) * 2];
    expect([at(15, 15), at(16, 15), at(15, 16), at(16, 16)]).toEqual([63, 63, 63, 63]);
    expect([at(14, 20), at(15, 20), at(16, 20), at(17, 20)]).toEqual([0, 127, 127, 0]);
    expect([at(14, 15), at(15, 14), at(0, 0)]).toEqual([0, 0, 0]);
    // Without blocks, as in HD, each keeps its own.
    const { cells: plain } = darkCells(terrain, false);
    expect(plain.filter((byte) => byte > 0)).toEqual(Uint8Array.of(255, 255));
  });

  it("reads the dark's own bit among a tile's flags", () => {
    expect(cells([1 | 4 | 8, 1 | 16, 255]).dark(0)).toBe(".......#####");
  });
});
