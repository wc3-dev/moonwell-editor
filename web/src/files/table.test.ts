import { describe, expect, it } from "vitest";
import {
  foldersOf,
  isIn,
  languageName,
  type Order,
  rowsOf,
  type Shown,
  sizeText,
} from "./table.ts";
import { fileAt } from "./testing.ts";

const files = [
  fileAt("text.txt", 10),
  fileAt("war3mapImported\\BTNSword10.blp", 5000),
  fileAt("war3mapImported\\BTNSword9.blp", 4000),
  fileAt("War3mapimported\\Units\\Tank.mdx", 90_000),
  fileAt("_HD.w3mod\\war3mapImported\\BTNSword9.blp", null),
  fileAt("_Locales\\deDE.w3mod\\Sound\\Hello.mp3", 700),
];
const all: Shown = { folder: "", filter: "", kind: null, mode: null, locale: null };
const byName: Order = { by: "name", down: false };
const paths = (shown: Partial<Shown>, order: Order = byName) =>
  rowsOf(files, { ...all, ...shown }, order).map(({ path }) => path);

describe("the folders", () => {
  it("are those of the names, whatever their letter case, with all that is in them counted", () => {
    const lines = foldersOf(files, () => false);
    expect(lines.map(({ path, depth, count, open }) => [path, depth, count, open])).toEqual([
      ["Sound", 0, 1, null],
      ["war3mapImported", 0, 4, true],
      ["War3mapimported\\Units", 1, 1, null],
    ]);
  });

  it("hide what is in a closed one", () => {
    const lines = foldersOf(files, (key) => key === "war3mapimported");
    expect(lines.map(({ name, open }) => [name, open])).toEqual([
      ["Sound", null],
      ["war3mapImported", false],
    ]);
  });

  it("have a file only by the whole name of the folder", () => {
    expect([isIn("Units\\a.mdx", "units"), isIn("Units2\\a.mdx", "Units")]).toEqual([true, false]);
  });
});

describe("the rows", () => {
  it("are in the order of their names, with numbers as numbers", () => {
    expect(paths({ folder: "war3mapImported" })).toEqual([
      "_HD.w3mod\\war3mapImported\\BTNSword9.blp",
      "war3mapImported\\BTNSword9.blp",
      "war3mapImported\\BTNSword10.blp",
      "War3mapimported\\Units\\Tank.mdx",
    ]);
  });

  it("can be sorted by size, where a file that is missing has none", () => {
    const sorted = paths({}, { by: "size", down: true });
    expect([sorted[0], sorted.at(-1)]).toEqual([
      "War3mapimported\\Units\\Tank.mdx",
      "_HD.w3mod\\war3mapImported\\BTNSword9.blp",
    ]);
  });

  it("are those with every word typed, of the type, the mode and the language", () => {
    expect(paths({ filter: "sword imported/ 10" })).toEqual(["war3mapImported\\BTNSword10.blp"]);
    expect(paths({ kind: "model" })).toEqual(["War3mapimported\\Units\\Tank.mdx"]);
    expect(paths({ mode: "hd" })).toEqual(["_HD.w3mod\\war3mapImported\\BTNSword9.blp"]);
    expect(paths({ locale: "deDE" })).toEqual(["_Locales\\deDE.w3mod\\Sound\\Hello.mp3"]);
    expect(paths({ locale: "" })).toHaveLength(5);
  });
});

describe("what is written", () => {
  it("of a size has two or three digits", () => {
    expect([0, 999, 1000, 20_480, 1_020_000, 5_500_000].map(sizeText)).toEqual([
      "0 B",
      "999 B",
      "1.0 KB",
      "20 KB",
      "996 KB",
      "5.2 MB",
    ]);
  });

  it("of a language is its name and country", () => {
    expect(languageName("deDE")).toBe("German (Germany)");
  });
});
