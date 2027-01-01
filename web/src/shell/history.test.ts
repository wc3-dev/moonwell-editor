import { beforeEach, describe, expect, it, vi } from "vitest";
import type { Opened, PageSubject, Place } from "../controls/index.ts";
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

it("goes by the later of two places with one key, as the earlier one can have gone for good", () => {
  let info = "read first";
  const placeOf = (key: string) => {
    const now = info;
    return { place: { ...place(key), there: () => info === now }, subject: undefined };
  };
  history.visit(placeOf("a"));
  info = "read again";
  history.visit(placeOf("a"));
  history.visit(placeOf("b"));
  expect(shown(history.behind)).toEqual([["a", -1]]);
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

const objects = { page: { id: "showObjects" } } as unknown as PageSubject;
const map = { page: { id: "showTerrain" } } as unknown as PageSubject;

it("takes places of two pages by the same key for two", () => {
  history.visit({ place: place("a"), subject: objects });
  history.visit({ place: place("a"), subject: map });
  expect(shown(history.behind)).toEqual([["a", -1]]);
});

it("has the first place on a page that showed none take over from the page, and one on another page come after it", () => {
  history.visit({ place: place("a"), subject: objects });
  history.visit({ place: place("map"), subject: map, standing: "bare" });
  expect(history.isBare).toBe(true);
  history.visit({ place: place("b"), subject: map });
  expect(history.isBare).toBe(false);
  expect(shown(history.behind)).toEqual([["a", -1]]);

  history.visit({ place: place("page"), subject: objects, standing: "bare" });
  history.visit({ place: place("c"), subject: map });
  expect(shown(history.behind)).toEqual([
    ["page", -1],
    ["b", -2],
    ["a", -3],
  ]);
});

it("has what a page shows once it is there take over from the page, and keeps what lies ahead", () => {
  history.visit({ place: place("page"), subject: map, standing: "bare" });
  history.visit({ place: place("a"), subject: objects });
  history.move(-1);
  history.settle(place("b"));
  expect(history.isBare).toBe(false);
  expect(shown(history.ahead)).toEqual([["a", 1]]);
  history.move(1);
  expect(shown(history.behind)).toEqual([["b", -1]]);
});

it("leaves out what the user only came through", () => {
  history.visit({ place: place("a"), subject: map });
  history.visit({ place: place("b"), subject: objects, standing: "passing" });
  history.visit({ place: place("c"), subject: objects });
  expect(shown(history.behind)).toEqual([["a", -1]]);
  // Also when it is what they were on the way to.
  history.visit({ place: place("d"), subject: map, standing: "passing" });
  history.visit({ place: place("d"), subject: map });
  history.visit({ place: place("e"), subject: map });
  expect(shown(history.behind).map(([key]) => key)).toEqual(["d", "c", "a"]);
});

describe("of a map and a campaign", () => {
  let at: Opened = "map";
  /** Goes from the one to the other, as the shell does: what the user leaves is told before. */
  const turn = (to: Opened) => {
    history.leave();
    at = to;
  };

  beforeEach(() => {
    at = "map";
    history = new History(() => at);
  });

  it("knows the places of the other one by what they were called", () => {
    const a = place("a");
    a.name = () => (at === "map" ? "Footman" : "none");
    a.there = () => at === "map";
    history.visit({ place: a, subject: undefined });
    turn("campaign");
    visit("a");
    expect(left).toEqual(["a"]);
    const [back] = history.behind;
    expect(back && history.nameOf(back.visit)).toBe("Footman");
    turn("map");
    if (back) history.goTo(back.visit);
    expect(shown(history.ahead)).toEqual([["a", 1]]);
  });

  it("forgets those of one alone, once another is open in its place", () => {
    visit("a", "b");
    turn("campaign");
    visit("c");
    turn("map");
    visit("d");
    history.forget("map");
    expect(shown(history.behind)).toEqual([]);
    visit("e");
    expect(shown(history.behind)).toEqual([["c", -1]]);
    history.forget("campaign");
    history.forget("map");
    expect(history.move(-1)).toBeUndefined();
  });
});
