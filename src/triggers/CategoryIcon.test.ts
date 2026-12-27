// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, within } from "@testing-library/svelte";
import { afterEach, beforeEach, describe, expect, it } from "vitest";
import { connect } from "../bridge/index.ts";
import { answered, FakeCore } from "../bridge/testing.ts";
import { iconAddress } from "../lists/index.ts";
import CategoryIcon from "./CategoryIcon.svelte";
import { cardNamed, catalogOf, entryOf, rowOf, showCards, showPanels } from "./testing.ts";

showPanels();
beforeEach(() => connect(new FakeCore(() => answered())));
afterEach(cleanup);

const pathOf = (name: string) => `ReplaceableTextures\\WorldEditUI\\${name}.blp`;
/** What shows a path: whether it is drawn, and the address of the game's picture. */
const shown = (path: string) => {
  const { container } = render(CategoryIcon, { path });
  const picture = container.querySelector("img")?.getAttribute("src");
  return { drawn: container.querySelector("svg") !== null, picture };
};

describe("the icon of a category", () => {
  it("is drawn, or the game's picture when there is no drawing, and nothing without a picture", () => {
    expect(shown(pathOf("Actions-Unit"))).toEqual({ drawn: true, picture: undefined });
    const path = pathOf("Actions-New");
    expect(shown(path)).toEqual({ drawn: false, picture: iconAddress(path) });
    expect(shown("")).toEqual({ drawn: false, picture: undefined });
  });

  it("is drawn for a line that is written, on a card and in a trigger that is opened", async () => {
    const catalog = catalogOf(entryOf("KillUnit", { title: "Unit - Kill", often: 0 }));
    const categories = catalog.categories.map((each) => ({
      ...each,
      icon: pathOf("Actions-Unit"),
    }));
    await showCards({ catalog: () => answered({ ...catalog, categories }) });
    const isDrawn = (element: Element) =>
      expect(element.querySelector('svg[viewBox="0 0 16 16"]')).not.toBeNull();
    await fireEvent.click(screen.getAllByRole("button", { name: "New Action" })[0] as Element);
    isDrawn(await screen.findByRole("option", { name: "KillUnit" }));
    isDrawn(screen.getByRole("button", { name: "Unit" }));
    await fireEvent.keyDown(screen.getByRole("combobox"), { key: "Escape" });
    isDrawn(within(cardNamed("Start")).getByRole("group", { name: "Kill Unit" }));
    await fireEvent.dblClick(await rowOf("Start"));
    await screen.findByRole("heading", { name: "Start" });
    isDrawn(screen.getByRole("group", { name: "Kill Unit" }));
  });
});
