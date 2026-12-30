// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/svelte";
import { createRawSnippet } from "svelte";
import { afterEach, expect, it, vi } from "vitest";
import Confirm from "./Confirm.svelte";
import Dialog from "./Dialog.svelte";
import PathDialog from "./PathDialog.svelte";

const snippet = (html: string) => createRawSnippet(() => ({ render: () => html }));
const children = snippet("<p>Go on?</p>");

afterEach(cleanup);

/** The names of the buttons, but for the one in the title bar. */
const names = () =>
  within(screen.getByRole("dialog"))
    .getAllByRole("button")
    .slice(1)
    .map((button) => button.textContent?.trim());
const focused = () => document.activeElement?.textContent?.trim();

it("has Cancel after the button that goes on, and the focus on Cancel when that takes something away", async () => {
  const oncancel = vi.fn();
  render(Confirm, {
    props: { title: "Delete", action: "Delete", onconfirm: vi.fn(), oncancel, children },
  });
  expect(names()).toEqual(["Delete", "Cancel"]);
  await waitFor(() => expect(focused()).toBe("Cancel"));
  await fireEvent.click(screen.getByRole("button", { name: "Cancel" }));
  expect(oncancel).toHaveBeenCalledOnce();
});

it("has the focus on Cancel also when its text has a button", async () => {
  const text = snippet("<p><button>Used here</button></p>");
  render(Confirm, {
    props: {
      title: "Delete",
      action: "Delete",
      onconfirm: vi.fn(),
      oncancel: vi.fn(),
      children: text,
    },
  });
  await waitFor(() => expect(focused()).toBe("Cancel"));
});

it("has the focus on the button that goes on when that takes nothing away", async () => {
  render(Confirm, {
    props: {
      title: "Reload",
      action: "Reload",
      danger: false,
      onconfirm: vi.fn(),
      oncancel: vi.fn(),
      children,
    },
  });
  expect(names()).toEqual(["Reload", "Cancel"]);
  await waitFor(() => expect(focused()).toBe("Reload"));
});

it("has the focus in the box of a path", async () => {
  render(PathDialog, {
    props: { title: "Open", label: "Path", action: "Open", onpath: vi.fn(), oncancel: vi.fn() },
  });
  expect(names()).toEqual(["Open", "Cancel"]);
  await waitFor(() =>
    expect(document.activeElement).toBe(screen.getByRole("textbox", { name: "Path" })),
  );
});

it("has no button that leaves it when it has no other, unless that has a name", async () => {
  const props = { title: "About", oncancel: vi.fn(), children };
  const { rerender } = render(Dialog, { props });
  expect(names()).toEqual([]);
  await rerender({ ...props, leave: "Close" });
  expect(names()).toEqual(["Close"]);
});

it("gives the focus to what scrolls under its title, when nothing in it takes that", async () => {
  render(Dialog, { props: { title: "Preferences", oncancel: vi.fn(), focus: false, children } });
  await waitFor(() => expect(focused()).toBe("Go on?"));
});

it("cannot be left with Cancel while it is busy", () => {
  const actions = snippet("<button>Making</button>");
  render(Dialog, { props: { title: "New map", oncancel: vi.fn(), busy: true, actions, children } });
  expect(screen.getByRole<HTMLButtonElement>("button", { name: "Cancel" }).disabled).toBe(true);
});
