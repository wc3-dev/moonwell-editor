import { describe, expect, it, test } from "vitest";
import { mapAt } from "../bridge/testing.ts";
import { placeOf, titleOf } from "./names.ts";
import { stateOf } from "./testing.ts";

test.each([
  ["D:\\Maps\\Arena", "Arena", "D:\\Maps"],
  ["D:\\Maps\\Troll Valley.w3x", "Troll Valley.w3x", "D:\\Maps"],
  ["C:/Maps/Arena", "Arena", "C:/Maps"],
  ["D:\\Maps\\Arena\\", "Arena", "D:\\Maps"],
  ["D:\\Arena", "Arena", "D:\\"],
  ["\\\\server\\maps\\Arena", "Arena", "\\\\server\\maps"],
  ["Arena", "Arena", ""],
])("%s is %s in %s", (path, name, folder) => {
  expect(placeOf(path)).toEqual({ name, folder });
});

describe("a map's title", () => {
  const titled = (title: string | null) =>
    titleOf({ info: mapAt("Arena.w3x"), state: { ...stateOf(1), title } });

  it("is without the game's colour codes", () => {
    expect(titled("|cffFFCC00Troll|r Arena")).toBe("Troll Arena");
  });

  it("is its file's name when it has none", () => {
    expect(titled(null)).toBe("Arena.w3x");
    expect(titled("|cffffcc00|r ")).toBe("Arena.w3x");
  });
});
