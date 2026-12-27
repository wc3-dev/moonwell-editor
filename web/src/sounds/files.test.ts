import { describe, expect, it } from "vitest";
import type { GameSound } from "../bridge/index.ts";
import { foldersOf, isFound, plainOf, type Row, rowOf, rowsOf } from "./files.ts";

const file = (path: string, label = ""): GameSound => ({ path, label, music: false });
const shown = (rows: Row[]) =>
  rows.map((row) => `${" ".repeat(row.depth)}${row.name}${row.folder ? ` ${row.count}` : ""}`);

describe("the tree of the sound files", () => {
  const files = [
    file("Units/Orc/Grunt10.ogg"),
    file("Units/Orc/Grunt2.ogg"),
    file("Sound/Hint.flac"),
    file("Loose.wav"),
    file("units/Human/Peasant1.ogg"),
  ];

  it("has the folders first, by their names, with how many files are in each", () => {
    expect(shown(rowsOf(files, () => false))).toEqual(["Sound 1", "Units 3", "Loose.wav"]);
    expect(shown(rowsOf(files, () => true))).toEqual([
      "Sound 1",
      " Hint.flac",
      "Units 3",
      " Human 1",
      "  Peasant1.ogg",
      " Orc 2",
      "  Grunt2.ogg",
      "  Grunt10.ogg",
      "Loose.wav",
    ]);
  });

  it("finds the row of a file in other letters or with another extension, its own first", () => {
    const rows = rowsOf([file("a/b.wav"), file("a/b.mp3"), file("a/c.flac")], () => true);
    const found = (path: string) => rows[rowOf(rows, path)]?.path;
    expect(["A/B.mp3", "a/B.WAV", "A/C.wav", "a"].map(found)).toEqual([
      "a/b.mp3",
      "a/b.wav",
      "a/c.flac",
      undefined,
    ]);
  });

  it("opens each folder by its own path, with either slash", () => {
    const rows = rowsOf([file("war3mapImported\\deep\\a.wav")], (path) => path !== "nothing");
    expect(rows.map(({ path }) => path)).toEqual([
      "war3mapImported",
      "war3mapImported/deep",
      "war3mapImported\\deep\\a.wav",
    ]);
    expect(foldersOf("a\\b/c.wav")).toEqual(["a", "a/b"]);
  });

  it("finds a file by words of its path and of what the game plays it by", () => {
    const grunt = file("Units/Orc/Grunt/GruntYes1.ogg", "GruntYes");
    expect(isFound(grunt, "orc yes")).toBe(true);
    expect(isFound(grunt, "ORC\\grunt")).toBe(true);
    expect(isFound(grunt, "orc what")).toBe(false);
  });

  it("takes two paths for the same whose slashes, letters or extension differ", () => {
    expect(plainOf("Units\\Orc\\Grunt.Yes1.WAV")).toBe(plainOf("units/orc/grunt.yes1.flac"));
    expect(plainOf("a.b/c")).toBe("a.b/c");
  });
});
