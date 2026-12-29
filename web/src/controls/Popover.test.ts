// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/svelte";
import { createRawSnippet } from "svelte";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import Dialog from "./Dialog.svelte";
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

it("has Tab go round between it and the dialog that it is over, and never to the page under them", async () => {
  const page = around.appendChild(document.createElement("button"));
  const text = createRawSnippet(() => ({ render: () => "<button>Opens</button>" }));
  render(Dialog, { props: { title: "Text", oncancel: vi.fn(), children: text } });
  const opens = screen.getByRole("button", { name: "Opens" });
  await vi.waitFor(() => expect(document.activeElement).toBe(opens));
  render(Popover, { props: { label: "Colour", anchor: opens, onclose, children } });
  const inside = screen.getByRole("button", { name: "Inside" });
  await vi.waitFor(() => expect(document.activeElement).toBe(inside));

  page.focus();
  expect(document.activeElement).toBe(inside);
  for (const shiftKey of [false, true]) {
    inside.focus();
    expect(await fireEvent.keyDown(inside, { key: "Tab", shiftKey })).toBe(false);
    expect(document.activeElement).toBe(opens);
  }
  page.focus();
  expect(document.activeElement).toBe(opens);
});

it("goes when what closes it lets go of its element first", async () => {
  const anchor = around.appendChild(document.createElement("button"));
  const { rerender } = render(Popover, { props: { label: "Colour", anchor, onclose, children } });
  await rerender({ anchor: null as unknown as HTMLElement });
  cleanup();
  expect(screen.queryByRole("dialog")).toBeNull();
});
