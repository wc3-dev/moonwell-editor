// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/svelte";
import { afterEach, beforeEach, expect, it } from "vitest";
import { useFolder } from "../settings/testing.ts";
import FilterBar from "./FilterBar.svelte";
import { FakePage, fieldOf, unitOf } from "./testing.ts";

beforeEach(() => useFolder());
afterEach(cleanup);

const button = (name: string | RegExp) => screen.getByRole("button", { name });
const show = () => {
  const page = new FakePage(unitOf([fieldOf({ id: "uhpm" })]));
  render(FilterBar, { panel: page.panel });
};

it("has room for what clears the filters always, so that no button moves from under the mouse", async () => {
  show();
  const clear = button("Clear filters");
  expect(clear.classList).toContain("invisible");
  await fireEvent.click(button("Changed only"));
  expect(button("Clear filters")).toBe(clear);
  expect(clear.classList).not.toContain("invisible");
  await fireEvent.click(clear);
  expect(button("Changed only").getAttribute("aria-pressed")).toBe("false");
  expect(clear.classList).toContain("invisible");
});

it("has room for all that the button of the categories can say, so that hiding one does not make it wider", async () => {
  show();
  const room = () =>
    [...button(/categor/i).querySelectorAll("[aria-hidden=true].invisible")].map(
      (each) => each.textContent,
    );
  const before = room();
  expect(before).toEqual(["All categories", "1 category hidden"]);
  await fireEvent.click(button("All categories"));
  await fireEvent.click(button("Stats"));
  expect(button("1 category hidden")).toBeTruthy();
  expect(room()).toEqual(before);
});

it("takes the focus into the list of the categories", async () => {
  show();
  await fireEvent.click(button("All categories"));
  await new Promise((resolve) => setTimeout(resolve, 20));
  expect(document.activeElement?.textContent?.trim()).toBe("Stats");
});
