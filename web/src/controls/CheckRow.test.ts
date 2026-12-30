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

it("is switched back by a second click, though it does not show the first one yet", async () => {
  const answers: (() => void)[] = [];
  const onchange = vi.fn((_on: boolean) => new Promise<void>((done) => answers.push(done)));
  render(CheckRow, { name: "Trees", on: false, onchange });
  const box = screen.getByRole<HTMLInputElement>("checkbox", { name: "Trees" });
  await fireEvent.click(box);
  await fireEvent.click(box);
  expect(onchange.mock.calls).toEqual([[true], [false]]);
  for (const answer of answers) answer();
  await vi.waitFor(async () => {
    await fireEvent.click(box);
    expect(onchange.mock.lastCall).toEqual([true]);
  });
});
