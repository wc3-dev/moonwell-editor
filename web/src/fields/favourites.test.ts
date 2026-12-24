import { beforeEach, describe, expect, it } from "vitest";
import { connect } from "../bridge/index.ts";
import { answered, FakeCore } from "../bridge/testing.ts";
import { useFolder } from "../settings/testing.ts";
import { favourites, switchFavourite } from "./favourites.ts";

let core: FakeCore;
beforeEach(() => {
  core = new FakeCore(() => answered());
  connect(core);
  useFolder();
});

describe("the favourites", () => {
  it("are kept for each kind, in the order they were marked", () => {
    switchFavourite("unit", "ugol");
    switchFavourite("unit", "uhpm");
    switchFavourite("item", "ides");
    switchFavourite("unit", "ugol");
    expect([favourites("unit"), favourites("item"), favourites("buff")]).toEqual([
      ["uhpm"],
      ["ides"],
      [],
    ]);
    expect(core.asked.map(({ args }) => (args as { value: unknown }).value)).toEqual([
      { unit: ["ugol"] },
      { unit: ["ugol", "uhpm"] },
      { unit: ["ugol", "uhpm"], item: ["ides"] },
      { unit: ["uhpm"], item: ["ides"] },
    ]);
  });

  it("are there again at the next start, but for what cannot be read", () => {
    useFolder({ state: '{"favourites": {"unit": ["ugol", 3], "item": "none", "hero": ["a"]}}' });
    expect([favourites("unit"), favourites("item")]).toEqual([["ugol"], []]);
    switchFavourite("unit", "uhpm");
    expect(core.asked.at(-1)?.args).toEqual({
      key: "favourites",
      value: { unit: ["ugol", "uhpm"] },
    });
  });

  it("are none in a file with something else by the name", () => {
    for (const other of ['"nope"', '["ugol"]', "null"]) {
      useFolder({ state: `{"favourites": ${other}}` });
      expect(favourites("unit"), other).toEqual([]);
    }
  });
});
