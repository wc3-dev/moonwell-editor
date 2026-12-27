import { describe, expect, it } from "vitest";
import {
  cardWidth,
  columnsFor,
  columnsToKeep,
  fitted,
  focused,
  grid,
  laidOut,
  placesToSave,
  titleInView,
} from "./layout.ts";

describe("titleInView", () => {
  const box = { id: 1, x: 100, y: 100, width: 340, height: 900 };

  it("is true for a card whose title bar shows, though its body runs off the bottom", () => {
    expect(titleInView(box, { x: 0, y: 0, zoom: 1 }, 800, 600)).toBe(true);
  });

  it("is false when the title bar is off any side", () => {
    expect(titleInView(box, { x: -200, y: 0, zoom: 1 }, 800, 600)).toBe(false);
    expect(titleInView(box, { x: 500, y: 0, zoom: 1 }, 800, 600)).toBe(false);
    expect(titleInView(box, { x: 0, y: -150, zoom: 1 }, 800, 600)).toBe(false);
    expect(titleInView(box, { x: 0, y: 490, zoom: 1 }, 800, 600)).toBe(false);
  });

  it("goes by the zoom", () => {
    expect(titleInView(box, { x: 0, y: 0, zoom: 2 }, 1000, 600)).toBe(true);
    expect(titleInView(box, { x: 0, y: 0, zoom: 3 }, 1000, 600)).toBe(false);
  });
});

describe("columnsFor", () => {
  it("stands a few short cards in one column", () => {
    expect(columnsFor([100, 100], 1.6)).toBe(1);
  });

  it("spreads tall cards out to fill the screen", () => {
    expect(columnsFor(new Array(18).fill(1000), 1.6)).toBe(9);
  });

  it("gives a wider screen more columns", () => {
    const heights = new Array(18).fill(1000);
    expect(columnsFor(heights, 2.5)).toBeGreaterThan(columnsFor(heights, 1.2));
  });

  it("has a limit", () => {
    expect(columnsFor(new Array(1000).fill(1000), 1.6)).toBe(16);
  });

  it("handles no cards and a screen not measured yet", () => {
    expect(columnsFor([], 1.6)).toBe(1);
    expect(columnsFor([100], Number.NaN)).toBe(1);
  });
});

describe("laidOut", () => {
  it("keeps a card that has a place", () => {
    const [box] = laidOut([{ id: 1, place: { x: 200, y: 400 }, height: 100 }], 1);
    expect(box).toEqual({ id: 1, x: 200, y: 400, width: cardWidth, height: 100 });
  });

  it("puts each new card in the shortest column", () => {
    const boxes = laidOut(
      [
        { id: 1, place: null, height: 300 },
        { id: 2, place: null, height: 100 },
        { id: 3, place: null, height: 100 },
        { id: 4, place: null, height: 100 },
      ],
      2,
    );
    const right = cardWidth + grid * 2;
    expect(boxes.map((box) => box.x)).toEqual([0, right, right, right]);
    expect(boxes[2]?.y).toBe(120);
  });

  it("places a new card clear of the cards that have a place", () => {
    const boxes = laidOut(
      [
        { id: 1, place: { x: 0, y: 0 }, height: 200 },
        { id: 2, place: null, height: 100 },
      ],
      1,
    );
    expect(boxes[1]?.y).toBe(220);
  });

  it("places it clear of one that stands across two columns too", () => {
    const place = (x: number) => ({ x, y: 0 });
    const boxes = laidOut(
      [
        { id: 1, place: place(0), height: 100 },
        { id: 2, place: place(360), height: 100 },
        { id: 3, place: null, height: 100 },
        { id: 4, place: null, height: 100 },
      ],
      2,
    );
    expect(boxes.slice(2).map(({ x, y }) => [x, y])).toEqual([
      [0, 120],
      [380, 120],
    ]);
  });
});

describe("columnsToKeep", () => {
  const cards = (...heights: number[]) =>
    heights.map((height, id) => ({ id, place: null, height }));
  const columnsOf = (...args: Parameters<typeof laidOut>) =>
    laidOut(...args).map(({ x }) => x / (cardWidth + grid * 2));

  it("leaves the others in their columns when a card grows", () => {
    const before = cards(100, 110, 50, 50);
    const kept = columnsToKeep(before, laidOut(before, 2), new Map());
    expect(columnsOf(before, 2)).toEqual([0, 1, 0, 1]);
    expect(columnsOf(cards(130, 110, 50, 50), 2)).toEqual([0, 1, 1, 0]);
    expect(columnsOf(cards(130, 110, 50, 50), 2, kept)).toEqual([0, 1, 0, 1]);
  });

  it("chooses one for a card that is new, and has none for one with a place", () => {
    const place = { x: 500, y: 0 };
    const now = [...cards(100, 110), { id: 7, place, height: 50 }];
    const kept = columnsToKeep(now, laidOut(now, 2), new Map([[1, 0]]));
    expect([...kept]).toEqual([
      [0, 0],
      [1, 0],
    ]);
  });
});

describe("placesToSave", () => {
  it("saves every card of the grid, so moving one does not move the rest", () => {
    const places = placesToSave(
      [
        { id: 1, x: 0, y: 0, width: 10, height: 10 },
        { id: 2, x: 400, y: 0, width: 10, height: 10 },
      ],
      { id: 2, x: 80, y: 60 },
    );
    expect(places).toEqual([
      { id: 1, x: 0, y: 0 },
      { id: 2, x: 80, y: 60 },
    ]);
  });
});

describe("fitted", () => {
  it("shows every card, never larger than life", () => {
    const view = fitted(
      [
        { id: 1, x: 100, y: 100, width: 300, height: 200 },
        { id: 2, x: 900, y: 500, width: 300, height: 700 },
      ],
      800,
      600,
    );
    expect(view.zoom).toBeLessThan(1);
    expect(view.x + 100 * view.zoom).toBeGreaterThanOrEqual(0);
    expect(view.y + 1200 * view.zoom).toBeLessThanOrEqual(600);
  });

  it("leaves a small grid at full size, at its top left", () => {
    const view = fitted([{ id: 1, x: 0, y: 0, width: 100, height: 100 }], 800, 600);
    expect(view.zoom).toBe(1);
  });

  it("stops at the smallest zoom asked for, at the top left", () => {
    const boxes = [{ id: 1, x: 40, y: 60, width: 340, height: 20000 }];
    expect(fitted(boxes, 800, 600).zoom).toBeLessThan(0.1 + 0.01);
    const view = fitted(boxes, 800, 600, 0.5);
    expect(view.zoom).toBe(0.5);
    expect(view.x + 40 * view.zoom).toBe(grid);
    expect(view.y + 60 * view.zoom).toBe(grid);
  });

  it("handles a grid with no cards", () => {
    expect(fitted([], 800, 600)).toEqual({ x: 20, y: 20, zoom: 1 });
  });
});

describe("focused", () => {
  it("centres a card across and puts its top near the top", () => {
    const view = focused({ id: 1, x: 500, y: 700, width: 300, height: 200 }, 900, 1);
    expect(view.x + 650).toBe(450);
    expect(view.y + 700).toBeLessThan(40);
  });
});
