import { describe, expect, it } from "vitest";
import type { TreeItem } from "../bridge/index.ts";
import { isScript, stillThere, withClosed, withOpened, withRoot } from "./opened.ts";

describe("a script", () => {
  it("is the map's own, a custom script and a trigger that is text, and nothing else", () => {
    for (const kind of ["root", "script", "custom"] as const) expect(isScript({ kind })).toBe(true);
    for (const kind of ["category", "trigger", "comment", "variable"] as const) {
      expect(isScript({ kind })).toBe(false);
    }
  });
});

describe("opening", () => {
  it("adds a script at the end and shows it", () => {
    expect(withOpened({ ids: [1], shown: 1 }, 2)).toEqual({ ids: [1, 2], shown: 2 });
  });

  it("goes to one that is open where it is", () => {
    expect(withOpened({ ids: [1, 2], shown: 2 }, 1)).toEqual({ ids: [1, 2], shown: 1 });
  });
});

describe("the map's own script", () => {
  it("is always open, before the others, and shows while no other does", () => {
    expect(withRoot({ ids: [], shown: null }, 0)).toEqual({ ids: [0], shown: 0 });
    expect(withRoot({ ids: [1, 2], shown: 2 }, 0)).toEqual({ ids: [0, 1, 2], shown: 2 });
    expect(withRoot({ ids: [1, 0], shown: 0 }, 0)).toEqual({ ids: [0, 1], shown: 0 });
  });
});

describe("closing", () => {
  const ids = [1, 2, 3];

  it("leaves another that shows as it is", () => {
    expect(withClosed({ ids, shown: 3 }, 2)).toEqual({ ids: [1, 3], shown: 3 });
  });

  it("the one that shows goes to the next, or from the last to the one before", () => {
    expect(withClosed({ ids, shown: 2 }, 2)).toEqual({ ids: [1, 3], shown: 3 });
    expect(withClosed({ ids, shown: 3 }, 3)).toEqual({ ids: [1, 2], shown: 2 });
    expect(withClosed({ ids: [1], shown: 1 }, 1)).toEqual({ ids: [], shown: null });
  });
});

describe("what the map still has", () => {
  const items = (...ids: number[]) =>
    new Map(ids.map((id) => [id, { kind: "custom" } as TreeItem]));

  it("is without the scripts deleted", () => {
    expect(stillThere({ ids: [1, 2, 3], shown: 1 }, items(1, 3))).toEqual({
      ids: [1, 3],
      shown: 1,
    });
  });

  it("is without an ordinary trigger that has the id of a script", () => {
    const there = items(1, 2).set(3, { kind: "trigger" } as TreeItem);
    expect(stillThere({ ids: [1, 2, 3], shown: 3 }, there)).toEqual({ ids: [1, 2], shown: 2 });
  });

  it("shows the next one there is when the one shown is gone, else the one before", () => {
    const opened = { ids: [1, 2, 3, 4], shown: 2 };
    expect(stillThere(opened, items(1, 4)).shown).toBe(4);
    expect(stillThere(opened, items(1)).shown).toBe(1);
    expect(stillThere(opened, items())).toEqual({ ids: [], shown: null });
  });
});
