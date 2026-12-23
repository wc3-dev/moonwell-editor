// @vitest-environment jsdom
import { cleanup, fireEvent, screen, waitFor, within } from "@testing-library/svelte";
import { flushSync, unmount } from "svelte";
import { afterEach, describe, expect, it, vi } from "vitest";
import { editAUnit, type FakeCore } from "./bridge/testing.ts";
import { startEditor } from "./editor.ts";

const map = "C:\\Maps\\Sample";
let core: FakeCore;
let app: Record<string, unknown> | undefined;

afterEach(() => {
  if (app) void unmount(app);
  app = undefined;
  cleanup();
  vi.unstubAllGlobals();
  expect(core.unanswered).toEqual([]);
});

async function openTheMap(): Promise<void> {
  core = editAUnit();
  vi.stubGlobal("fetch", core.fetch);
  app = startEditor(core, document.body);
  flushSync();
  await waitFor(() => expect(button("Open map folder…").disabled).toBe(false));
  await fireEvent.click(button("Open map folder…"));
  const box = await screen.findByLabelText("The path of a map folder or archive (.w3x, .w3m)");
  await fireEvent.input(box, { target: { value: map } });
  await fireEvent.click(button("Open"));
  // It opens on its terrain.
  await screen.findByText("The map has no terrain file (war3map.w3e), so its ground is not drawn.");
  await fireEvent.click(button("Object Editor"));
  await screen.findByRole("tree");
}

/** Opens the tree's folders one by one, and picks the Footman. */
async function pickTheFootman(): Promise<void> {
  const tree = screen.getByRole("tree");
  await fireEvent.click(await within(tree).findByRole("button", { name: /^Human/ }));
  await fireEvent.click(within(tree).getByRole("button", { name: /^Melee/ }));
  await fireEvent.click(within(tree).getAllByRole("button", { name: /^Units/ })[0] as Element);
  await fireEvent.click(within(tree).getByRole("treeitem", { name: /hfoo$/ }));
  await screen.findByRole("heading", { level: 1, name: /hfoo/ });
}

const button = (name: string) => screen.getByRole("button", { name }) as HTMLButtonElement;
const status = () => screen.getByRole("status").textContent?.trim();
const life = () => screen.getByRole("textbox", { name: /^Hit Points Maximum/ }) as HTMLInputElement;
const press = (key: string, target: EventTarget = document.body, more: KeyboardEventInit = {}) =>
  fireEvent.keyDown(target as Element, { key, ...more });
const ctrl = (key: string, target?: EventTarget) => press(key, target, { ctrlKey: true });

describe("the editor", () => {
  it("opens a map, changes a unit, undoes, redoes and saves", async () => {
    await openTheMap();
    expect(document.title).toBe(`${map} — Moonwell Editor`);
    expect(screen.getByText("No unsaved changes")).toBeTruthy();

    await pickTheFootman();
    const before = life().value;

    // A value the core refuses stays, with the reason.
    await fireEvent.input(life(), { target: { value: "lots" } });
    await press("Enter", life());
    expect((await screen.findByRole("alert")).textContent).toContain('not "lots"');
    expect(life().value).toBe("lots");
    await press("Escape", life());
    expect(life().value).toBe(before);
    expect(screen.queryByRole("alert")).toBeNull();

    await fireEvent.input(life(), { target: { value: "500" } });
    await press("Enter", life());
    await screen.findByText("● Unsaved changes");
    await waitFor(() => expect(button("Undo").disabled).toBe(false));
    await waitFor(() =>
      expect(core.names.filter((each) => each === "objects.object").length).toBe(2),
    );
    expect(life().value).toBe("500");

    // Another map waits for what happens to the edit.
    await fireEvent.click(button("Open a map folder"));
    const box = await screen.findByLabelText("The path of a map folder or archive (.w3x, .w3m)");
    await fireEvent.input(box, { target: { value: map } });
    await fireEvent.click(button("Open"));
    await screen.findByText("The map has unsaved changes. Save them before opening another map?");
    await fireEvent.click(button("Cancel"));
    expect(life().value).toBe("500");

    // In a box the keys are the box's own.
    await ctrl("z", life());
    expect(core.names).not.toContain("map.undo");
    await ctrl("z");
    await waitFor(() => expect(life().value).toBe(before));
    expect(status()).toBe("Undone");
    await ctrl("z");
    await waitFor(() => expect(status()).toBe("Nothing to undo"));
    await ctrl("y");
    await waitFor(() => expect(life().value).toBe("500"));

    await ctrl("s");
    await waitFor(() => expect(status()).toMatch(/^Saved 1 file · backup in Sample.backup\\/));
    expect(screen.getByText("No unsaved changes")).toBeTruthy();
  });

  it("sends what is typed before the page goes", async () => {
    await openTheMap();
    await pickTheFootman();
    await fireEvent.input(life(), { target: { value: "500" } });

    window.dispatchEvent(new Event("beforeunload"));

    await screen.findByText("● Unsaved changes");
  });

  it("says when the core is gone", async () => {
    await openTheMap();
    core.lose();
    await screen.findByText(/^The connection to the editor's core is lost/);
    await ctrl("z");
    await waitFor(() => expect(status()).toMatch(/^The connection to the editor's core is lost/));
  });
});
