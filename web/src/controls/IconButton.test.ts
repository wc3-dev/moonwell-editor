// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/svelte";
import { afterEach, expect, it, vi } from "vitest";
import { icons } from "./icons.ts";
import { IconButton } from "./index.ts";

afterEach(cleanup);

it.each([
  ["each click of a double click", {}, 2],
  ["a double click once, when it is to", { once: true }, 1],
])("takes %s", async (_, more, times) => {
  const onclick = vi.fn();
  render(IconButton, { name: "Take out", icon: icons.x, onclick, ...more });
  const button = screen.getByRole("button", { name: "Take out" });
  await fireEvent.click(button, { detail: 1 });
  await fireEvent.click(button, { detail: 2 });
  expect(onclick).toHaveBeenCalledTimes(times);
});
