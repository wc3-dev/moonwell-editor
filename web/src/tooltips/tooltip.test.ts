// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/svelte";
import { afterEach, beforeEach, expect, it } from "vitest";
import { connect } from "../bridge/index.ts";
import { answered, FakeCore } from "../bridge/testing.ts";
import { fieldOf, unitOf } from "../fields/testing.ts";
import { useFolder } from "../settings/testing.ts";
import Tooltip from "./Tooltip.svelte";

const text = (id: string, value: string, level = 0) =>
  fieldOf({ id, type: "string", value, level });

beforeEach(() => {
  useFolder();
  connect(new FakeCore(() => answered()));
});
afterEach(cleanup);

it("shows an object's title with its key in gold, its costs, and its text in the game's colours", () => {
  const { container } = render(Tooltip, {
    object: unitOf([
      text("utip", "Train Footman"),
      text("utub", "A |cffff0000red|r unit.|n<AHhb,Dur1>"),
      text("uhot", "F"),
      fieldOf({ id: "ugol", value: "135" }),
      text("uico", "BTNFootman.blp"),
    ]),
  });
  expect(screen.getByText("F").style.color).toBe("rgb(255, 204, 0)");
  expect(screen.getByText("red").style.color).toBe("rgb(255, 0, 0)");
  expect(screen.getByTitle("Gold").textContent?.replace(/\s+/g, " ").trim()).toBe("Gold 135");
  expect(screen.getByText("<AHhb,Dur1>").className).toContain("opacity");
  expect(container.querySelector("img")?.src).toMatch(/icon\?path=BTNFootman/);
});

it("goes from level to level, and shows the last of an object with fewer", async () => {
  const ability = (id: string, levels: number) =>
    unitOf(
      Array.from({ length: levels }, (_, at) => text("atp1", `${id} at ${at + 1}`, at + 1)),
      { kind: "ability", id, levels },
    );
  const { rerender } = render(Tooltip, { object: ability("AHhb", 3) });
  const next = () => screen.getByRole<HTMLButtonElement>("button", { name: "Next level" });
  await fireEvent.click(next());
  await fireEvent.click(next());
  expect(screen.getByText("AHhb at 3")).toBeTruthy();
  expect([screen.getByText("Level 3 of 3") !== null, next().disabled]).toEqual([true, true]);
  await rerender({ object: ability("AHbz", 2) });
  expect(screen.getByText("AHbz at 2")).toBeTruthy();
  await rerender({ object: ability("AHds", 3) });
  expect(screen.getByText("AHds at 3")).toBeTruthy();
});

it("says when there is none", () => {
  render(Tooltip, { object: unitOf([], { kind: "doodad" }) });
  expect(screen.getByText("No tooltip")).toBeTruthy();
});

it("shows a custom buff's text up to its first comma, as the game does", async () => {
  const curse = [text("ftip", "Curse, minor"), text("fube", "Slow, and weak")];
  const { rerender } = render(Tooltip, {
    object: unitOf(curse, { kind: "buff", id: "B000", baseId: "Bcrs" }),
  });
  expect(screen.getByText(/^Slow/).textContent).toBe("Slow");
  expect(screen.getByText("Curse, minor")).toBeTruthy();
  await rerender({ object: unitOf(curse, { kind: "buff", id: "Bcrs" }) });
  expect(screen.getByText(/^Slow/).textContent).toBe("Slow, and weak");
});
