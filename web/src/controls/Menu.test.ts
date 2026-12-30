// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/svelte";
import { afterEach, describe, expect, it } from "vitest";
import Menu from "./Menu.svelte";

afterEach(() => {
  cleanup();
  document.body.replaceChildren();
});

function put(tag: string): HTMLElement {
  const element = document.createElement(tag);
  document.body.append(element);
  return element;
}

/** Opens a menu of one entry while an element has the focus, which the menu takes. */
async function open(from: HTMLElement, run: () => void = () => {}): Promise<HTMLElement> {
  from.focus();
  const { unmount } = render(Menu, {
    label: "Tree",
    items: [{ name: "Entry", run }],
    at: { x: 0, y: 0 },
    onclose: () => unmount(),
  });
  await waitFor(() => expect(document.activeElement).toBe(screen.getByRole("menu")));
  return screen.getByRole("menuitem", { name: "Entry" });
}

const closed = () => waitFor(() => expect(screen.queryByRole("menu")).toBeNull());

describe("the focus after a menu", () => {
  it("is where it was, after Esc and after an entry", async () => {
    const tree = put("input");
    await open(tree);
    await fireEvent.keyDown(screen.getByRole("menu"), { key: "Escape" });
    await closed();
    expect(document.activeElement).toBe(tree);

    await fireEvent.click(await open(tree));
    await closed();
    expect(document.activeElement).toBe(tree);
  });

  it("is where an entry has put it", async () => {
    const [tree, name] = [put("input"), put("input")];
    await fireEvent.click(await open(tree, () => name.focus()));
    await closed();
    expect(document.activeElement).toBe(name);
  });
});

it("takes a key that is held for one press", async () => {
  const button = put("button");
  let [ran, pressed] = [0, 0];
  button.addEventListener("keydown", () => pressed++);
  const entry = await open(button, () => ran++);
  await fireEvent.keyDown(entry, { key: "Enter", repeat: true });
  expect(ran).toBe(0);

  await fireEvent.keyDown(entry, { key: "Enter" });
  await closed();
  await fireEvent.keyDown(button, { key: "Enter", repeat: true });
  expect([ran, pressed]).toEqual([1, 0]);

  await fireEvent.keyDown(button, { key: "Enter" });
  expect(pressed).toBe(1);
});

it("leaves the rest of the page to the mouse while it is open", async () => {
  await open(put("input"));
  await new Promise((done) => setTimeout(done, 50));
  expect(document.body.style.pointerEvents).not.toBe("none");
});

it("closes for a press of the right button beside it, and not for one on it", async () => {
  const entry = await open(put("input"));
  await fireEvent.pointerDown(entry, { button: 2 });
  expect(screen.queryByRole("menu")).toBeTruthy();
  await fireEvent.pointerDown(document.body, { button: 2 });
  await closed();
});

it("keeps the focus when Tab is pressed", async () => {
  await open(put("input"));
  // False when the menu took the key, so that the browser does not move the focus.
  expect(await fireEvent.keyDown(screen.getByRole("menu"), { key: "Tab" })).toBe(false);
});
