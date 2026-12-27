// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/svelte";
import { afterEach, expect, it, vi } from "vitest";
import { playerRules } from "../bridge/index.ts";
import PlayerColors from "./PlayerColors.svelte";
import { playerColors } from "./playerColors.ts";

afterEach(cleanup);

function show() {
  const onpick = vi.fn();
  render(PlayerColors, { label: "Team colour", player: 0, onpick });
  return onpick;
}
const color = (name: string) => screen.getByRole("radio", { name });

it("has a colour for each player, as the game does", () => {
  expect(playerColors).toHaveLength(playerRules.colors.length);
  expect([playerColors[0]?.css, playerColors[1]?.css]).toEqual(["#ff0303", "#0042ff"]);
});

it("is picked with a click", async () => {
  const onpick = show();
  expect(color("Player 1: Red").getAttribute("aria-checked")).toBe("true");
  await fireEvent.click(color("Player 2: Blue"));
  expect(onpick).toHaveBeenCalledWith(1);
});

it("is picked with the arrow keys", async () => {
  const onpick = show();
  color("Player 1: Red").focus();
  await fireEvent.keyDown(color("Player 1: Red"), { key: "ArrowRight" });
  await waitFor(() => expect(onpick).toHaveBeenCalledWith(1));
});

it("leaves an arrow with Alt to the window, which may take it", async () => {
  const onpick = show();
  const red = color("Player 1: Red");
  red.focus();
  const taken = vi.fn(
    (event: KeyboardEvent) => event.key === "ArrowRight" && event.preventDefault(),
  );
  window.addEventListener("keydown", taken);
  // False when something took the key.
  expect(await fireEvent.keyDown(red, { key: "ArrowDown", altKey: true })).toBe(true);
  expect(await fireEvent.keyDown(red, { key: "ArrowRight", altKey: true })).toBe(false);
  window.removeEventListener("keydown", taken);
  expect(taken.mock.calls.map(([{ key, altKey }]) => [key, altKey])).toEqual([
    ["ArrowDown", true],
    ["ArrowRight", true],
  ]);
  expect(onpick).not.toHaveBeenCalled();
  expect(document.activeElement).toBe(red);
});
