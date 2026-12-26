// @vitest-environment jsdom
import { fireEvent, render, screen } from "@testing-library/svelte";
import { expect, it, vi } from "vitest";
import CheckRow from "./CheckRow.svelte";

it("is on when it is told so, not when it is clicked", async () => {
  const onchange = vi.fn();
  const { rerender } = render(CheckRow, { name: "Fog", on: true, onchange });
  const box = screen.getByRole<HTMLInputElement>("checkbox", { name: "Fog" });
  await fireEvent.click(box);
  expect(onchange).toHaveBeenCalledExactlyOnceWith(false);
  expect(box.checked).toBe(true);
  await rerender({ on: false });
  expect(box.checked).toBe(false);
  await rerender({ on: null });
  await fireEvent.click(box);
  expect([onchange.mock.lastCall, box.indeterminate]).toEqual([[true], true]);
});
