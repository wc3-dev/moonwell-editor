import { describe, expect, it } from "vitest";
import { foldByKey, goByKey } from "./listKeys.ts";

const press = (key: string, held: { altKey?: boolean; ctrlKey?: boolean } = {}) => ({
  key,
  altKey: false,
  ctrlKey: false,
  ...held,
});
type Lines = Parameters<typeof goByKey>[1];
const goes = (key: string, lines: Partial<Lines>) =>
  goByKey(press(key), { at: 0, count: 10, ...lines });

describe("a key in a list", () => {
  it("goes a line up or down, or to an end, and stays where there is no more", () => {
    expect(goes("ArrowDown", { at: 3 })).toBe(4);
    expect(goes("ArrowUp", { at: 3 })).toBe(2);
    expect(goes("ArrowDown", { at: 9 })).toBe(9);
    expect(goes("ArrowUp", { at: 0 })).toBe(0);
    expect(goes("Home", { at: 3 })).toBe(0);
    expect(goes("End", { at: 3 })).toBe(9);
  });

  it("goes to the first line from none, but End to the last", () => {
    for (const key of ["ArrowDown", "ArrowUp", "Home", "PageDown"])
      expect(goes(key, { at: -1, page: 4 })).toBe(0);
    expect(goes("End", { at: -1 })).toBe(9);
  });

  it("goes nowhere in an empty list, whose key it is still", () => {
    for (const key of ["ArrowDown", "ArrowUp", "Home", "End"])
      expect(goes(key, { at: -1, count: 0 })).toBe(-1);
  });

  it("goes as many lines as fit in view, for a list that says how many", () => {
    expect(goes("PageDown", { at: 3, page: 4 })).toBe(7);
    expect(goes("PageUp", { at: 3, page: 4 })).toBe(0);
    expect(goes("PageDown", { at: 3 })).toBeNull();
  });

  it("goes along the rows of things side by side", () => {
    expect(goes("ArrowRight", { at: 3, columns: 4 })).toBe(4);
    expect(goes("ArrowLeft", { at: 4, columns: 4 })).toBe(3);
    expect(goes("ArrowDown", { at: 3, columns: 4 })).toBe(7);
    expect(goes("ArrowDown", { at: 7, columns: 4 })).toBe(9);
    expect(goes("ArrowRight", { at: 3 })).toBeNull();
  });

  it("stays where it is in the outmost rows of things side by side", () => {
    expect(goes("ArrowUp", { at: 3, columns: 4 })).toBe(3);
    expect(goes("ArrowDown", { at: 8, columns: 4 })).toBe(8);
    expect(goes("ArrowUp", { at: -1, columns: 4 })).toBe(0);
    expect(goes("ArrowDown", { at: -1, count: 0, columns: 4 })).toBe(-1);
  });

  it("passes what cannot be picked, and stays when there is nothing else", () => {
    const passes = (index: number) => [0, 1, 4, 5, 9].includes(index);
    expect(goes("ArrowDown", { at: 3, passes })).toBe(6);
    expect(goes("ArrowUp", { at: 6, passes })).toBe(3);
    expect(goes("ArrowUp", { at: 2, passes })).toBe(2);
    expect(goes("ArrowDown", { at: 8, passes })).toBe(8);
    expect(goes("ArrowUp", { at: -1, passes })).toBe(2);
    expect(goes("Home", { at: 6, passes })).toBe(2);
    expect(goes("End", { at: 2, passes })).toBe(8);
  });

  it("is the text box's when the list belongs to one, all but the arrows", () => {
    expect(goes("Home", { underBox: true })).toBeNull();
    expect(goes("End", { underBox: true })).toBeNull();
    expect(goes("ArrowDown", { underBox: true })).toBe(1);
  });

  it("is none of the list's with Alt or Ctrl, nor when it is another one", () => {
    expect(goByKey(press("ArrowDown", { altKey: true }), { at: 0, count: 10 })).toBeNull();
    expect(goByKey(press("Home", { ctrlKey: true }), { at: 0, count: 10 })).toBeNull();
    expect(goes("a", {})).toBeNull();
  });
});

it("Right opens a line of a tree, and Left closes it", () => {
  expect(foldByKey(press("ArrowRight"))).toBe(true);
  expect(foldByKey(press("ArrowLeft"))).toBe(false);
  expect(foldByKey(press("ArrowLeft", { altKey: true }))).toBeNull();
  expect(foldByKey(press("ArrowDown"))).toBeNull();
});
