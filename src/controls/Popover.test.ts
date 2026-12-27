// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/svelte";
import { createRawSnippet } from "svelte";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { dialogOpens } from "./dialogs.ts";
import Popover from "./Popover.svelte";

const children = createRawSnippet(() => ({ render: () => "<button>Inside</button>" }));
const onclose = vi.fn();
let around: HTMLElement;

beforeEach(() => {
  onclose.mockClear();
  around = document.body.appendChild(document.createElement("div"));
});
afterEach(() => {
  cleanup();
  around.remove();
});

function open(): HTMLElement {
  const anchor = around.appendChild(document.createElement("button"));
  anchor.focus();
  render(Popover, { props: { label: "Colour", anchor, onclose, children } });
  return screen.getByRole("dialog", { name: "Colour" });
}

it("takes the key that opened it for one press while that is held", async () => {
  open();
  const inside = screen.getByRole("button", { name: "Inside" });
  // The browser clicks a button for each Enter that is not prevented.
  expect(await fireEvent.keyDown(inside, { key: "Enter", repeat: true })).toBe(false);
  expect(await fireEvent.keyDown(inside, { key: "Enter" })).toBe(true);
});

it("stays under a dialog that opens, and closes for one that it would lie over", () => {
  expect(open().className).toContain("z-20");
  dialogOpens()();
  expect(onclose).not.toHaveBeenCalled();
  cleanup();

  around.setAttribute("role", "dialog");
  expect(open().className).toContain("z-40");
  dialogOpens()();
  expect(onclose).toHaveBeenCalledOnce();
});
