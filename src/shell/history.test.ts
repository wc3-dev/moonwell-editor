import { beforeEach, expect, it, vi } from "vitest";
import type { Place, Subject } from "../controls/index.ts";
import { History, type Step } from "./history.svelte.ts";

let history: History;
const left: string[] = [];

const place = (key: string): Place => ({
  key,
  name: () => key.toUpperCase(),
  note: key,
  show: vi.fn(),
  leave: () => left.push(key),
});
const visit = (...keys: string[]) => {
  for (const key of keys) history.visit({ place: place(key), subject: undefined });
};
const shown = (steps: Step[]) => steps.map(({ visit, by }) => [visit.place.key, by]);

beforeEach(() => {
  history = new History();
  left.length = 0;
});

it("lists what is behind and ahead, the nearest first, each with the way there", () => {
  visit("a", "b", "c", "d");
  history.move(-2);
  expect(shown(history.behind)).toEqual([["a", -1]]);
  expect(shown(history.ahead)).toEqual([
    ["c", 1],
    ["d", 2],
  ]);
});

it("takes the same place twice in a row for one", () => {
  visit("a", "a");
  expect(history.behind).toEqual([]);
});

it("moves to a place, and nowhere past either end", () => {
  visit("a", "b");
  expect(history.move(1)).toBeUndefined();
  expect(history.move(-1)?.place.key).toBe("a");
  expect(history.move(-1)).toBeUndefined();
  expect(shown(history.ahead)).toEqual([["b", 1]]);
});

it("forgets what lay ahead when another place is visited", () => {
  visit("a", "b", "c");
  history.move(-2);
  visit("d");
  expect(shown(history.behind)).toEqual([["a", -1]]);
  expect(history.ahead).toEqual([]);
});

it("keeps the last hundred", () => {
  visit(...Array.from({ length: 105 }, (_, index) => String(index)));
  expect(history.behind).toHaveLength(99);
  expect(history.behind.at(-1)?.visit.place.key).toBe("5");
});

it("tells a place that the user leaves it, also when they come to it again", () => {
  visit("a", "b");
  history.move(-1);
  visit("a");
  expect(left).toEqual(["a", "b", "a"]);
});

it("passes a place that has gone, and takes the two visits around it for one", () => {
  const gone = new Set(["b"]);
  for (const key of ["a", "b", "a", "c", "b", "d"]) {
    history.visit({ place: { ...place(key), there: () => !gone.has(key) }, subject: undefined });
  }
  expect(shown(history.behind)).toEqual([
    ["c", -1],
    ["a", -2],
  ]);
  expect(history.move(-1)?.place.key).toBe("c");
  expect(shown(history.ahead)).toEqual([["d", 1]]);
  expect(history.move(-1)?.place.key).toBe("a");
  expect(history.move(-1)).toBeUndefined();
  expect(history.move(2)?.place.key).toBe("d");
});

it("begins with the place seen last while a page without one shows, and tells that once that it is left", () => {
  const objects = { page: { id: "showObjects" } } as unknown as Subject;
  const map = { page: { id: "showTerrain" } } as unknown as Subject;
  for (const key of ["a", "b", "c"]) history.visit({ place: place(key), subject: objects });
  history.move(-1);
  left.length = 0;
  history.shows(map);
  expect(left).toEqual(["b"]);
  expect(shown(history.behind)).toEqual([
    ["b", -1],
    ["a", -2],
  ]);
  expect(shown(history.ahead)).toEqual([["c", 1]]);

  expect(history.move(-1)?.place.key).toBe("b");
  history.shows(objects);
  expect(left).toEqual(["b"]);
  expect(shown(history.behind)).toEqual([["a", -1]]);

  // A place of the other page comes after it.
  history.shows(map);
  history.visit({ place: place("d"), subject: map });
  expect(left).toEqual(["b", "b"]);
  expect(shown(history.behind)).toEqual([
    ["b", -1],
    ["a", -2],
  ]);
});

it("is empty after a clear", () => {
  visit("a", "b");
  history.clear();
  expect(history.move(-1)).toBeUndefined();
  expect(history.behind).toEqual([]);
});
