// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, within } from "@testing-library/svelte";
import { afterEach, beforeEach, describe, expect, it } from "vitest";
import { connect } from "../bridge/index.ts";
import { answered, FakeCore } from "../bridge/testing.ts";
import { iconAddress } from "../lists/index.ts";
import { currentTheme, themeVariables } from "../settings/index.ts";
import CategoryIcon from "./CategoryIcon.svelte";
import { cardNamed, catalogOf, entryOf, rowOf, showCards } from "./testing.ts";

beforeEach(() => connect(new FakeCore(() => answered())));
afterEach(cleanup);

const files = import.meta.glob<string>("./icons/*.svg", {
  query: "?raw",
  import: "default",
  eager: true,
});
const pathOf = (name: string) => `ReplaceableTextures\\WorldEditUI\\${name}.blp`;
/** What shows a path: whether it is drawn, and the address of the game's picture. */
const shown = (path: string) => {
  const { container } = render(CategoryIcon, { path });
  const picture = container.querySelector("img")?.getAttribute("src");
  return { drawn: container.querySelector("svg") !== null, picture };
};

describe("a drawing", () => {
  it.each(Object.entries(files))("has the theme's colours only: %s", (_, svg) => {
    const root = new DOMParser().parseFromString(svg, "image/svg+xml").documentElement;
    const variables = Object.keys(themeVariables(currentTheme())).map((name) => `var(${name})`);
    expect(root.getAttribute("viewBox")).toBe("0 0 16 16");
    expect(variables).toContain(root.getAttribute("color"));
    for (const part of [root, ...root.querySelectorAll("*")]) {
      expect([null, "none", "currentColor"]).toContain(part.getAttribute("fill"));
      expect([null, "none", "currentColor"]).toContain(part.getAttribute("stroke"));
      expect([null, ...variables]).toContain(part.getAttribute("color"));
      expect(part.getAttribute("style")).toBeNull();
    }
  });
});

describe("the icon of a category", () => {
  it("is the drawing with the name of World Editor's picture", () => {
    expect(shown(pathOf("Actions-Unit"))).toEqual({ drawn: true, picture: undefined });
    expect(shown(pathOf("ACTIONS-UNIT"))).toEqual({ drawn: true, picture: undefined });
  });

  it("is the game's picture when there is no drawing, and nothing without a picture", () => {
    const path = pathOf("Actions-New");
    expect(shown(path)).toEqual({ drawn: false, picture: iconAddress(path) });
    expect(shown("")).toEqual({ drawn: false, picture: undefined });
  });

  it("is drawn on the shelf, on a card and in a trigger that is opened", async () => {
    const catalog = catalogOf(entryOf("KillUnit", { title: "Unit - Kill" }));
    const categories = catalog.categories.map((each) => ({
      ...each,
      icon: pathOf("Actions-Unit"),
    }));
    await showCards({ catalog: () => answered({ ...catalog, categories }) });
    const isDrawn = (element: Element) =>
      expect(element.querySelector('svg[viewBox="0 0 16 16"]')).not.toBeNull();
    const shelf = within(screen.getByRole("region", { name: "Functions" }));
    isDrawn(shelf.getByRole("option", { name: "Unit" }));
    isDrawn(shelf.getByRole("option", { name: "Unit - Kill" }));
    isDrawn(within(cardNamed("Start")).getByRole("group", { name: "Kill Unit" }));
    await fireEvent.dblClick(await rowOf("Start"));
    await screen.findByRole("heading", { name: "Start" });
    isDrawn(screen.getByRole("group", { name: "Kill Unit" }));
  });
});
