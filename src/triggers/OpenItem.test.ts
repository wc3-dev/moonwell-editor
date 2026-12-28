// @vitest-environment jsdom
import { cleanup, fireEvent, screen, waitFor } from "@testing-library/svelte";
import { afterEach, describe, expect, it } from "vitest";
import { answered } from "../bridge/testing.ts";
import { itemOf } from "../scripts/testing.ts";
import { cardOf, items, onStage, pickFromMenu, rowOf, showTriggers, spell } from "./testing.ts";

afterEach(cleanup);

/** The page with one of these on the stage. */
async function show(name: string) {
  const cards = [
    spell,
    cardOf(4, "Note", { kind: "comment", description: "Read me" }),
    cardOf(8, "Library", { kind: "script", code: "// library" }),
  ];
  const page = await showTriggers(
    { cards: ({ category }: { category: number }) => answered(category === 1 ? cards : []) },
    { items: [...items, itemOf(8, 1, "script", "Library"), itemOf(10, 0, "category", "Empty")] },
  );
  await fireEvent.click(await rowOf(name));
  await onStage(name);
  return page;
}

const text = (name: string) => screen.queryByRole("textbox", { name });
const switches = () =>
  screen
    .queryAllByRole<HTMLInputElement>("checkbox")
    .map((each) => each.labels?.[0]?.textContent?.trim());

describe("on the stage", () => {
  it("a trigger that is text has its script, its comment and its switches", async () => {
    const { map } = await show("Spell");
    expect(text("Script")?.textContent).toBe("// spell");
    expect(text("Comment")).not.toBeNull();
    expect(switches()).toEqual(["Enabled", "Initially on", "Run on map initialization"]);
    await fireEvent.click(screen.getByRole("checkbox", { name: "Run on map initialization" }));
    const options = { runOnInit: true };
    await waitFor(() => expect(map.asked("setOptions")).toEqual([{ id: 3, options }]));
  });

  it("a script that is no trigger is only on or off", async () => {
    await show("Library");
    expect(text("Script")?.textContent).toBe("// library");
    expect(text("Comment")).toBeNull();
    expect(switches()).toEqual(["Enabled"]);
  });

  it("a script opens in the script editor with its button", async () => {
    const { scripts } = await show("Spell");
    await fireEvent.click(screen.getByRole("button", { name: "Open in Script Editor" }));
    expect(scripts.shown?.id).toBe(3);
  });

  it("a comment is a box, which is sent when it is left", async () => {
    const { map } = await show("Note");
    const box = text("Comment") as HTMLTextAreaElement;
    expect([box.value, switches()]).toEqual(["Read me", []]);
    await fireEvent.input(box, { target: { value: "Read this" } });
    await fireEvent.blur(box);
    const options = { description: "Read this" };
    await waitFor(() => expect(map.asked("setOptions")).toEqual([{ id: 4, options }]));
  });

  it("a category has what is in it, each of which a click goes to", async () => {
    await show("Setup");
    const inside = ["Start", "Spell", "Note", "Variable_001", "Library"];
    for (const name of inside) screen.getByRole("button", { name });
    expect(screen.queryByRole("button", { name: "Old" })).toBeNull();
    await fireEvent.click(screen.getByRole("button", { name: "Note" }));
    await onStage("Note");
    expect((await rowOf("Note")).getAttribute("aria-selected")).toBe("true");
  });

  it("a category with nothing in it says so", async () => {
    await show("Empty");
    screen.getByText("Nothing here yet.");
  });

  it("each has the menu of its row at its name, and is renamed there", async () => {
    const { map } = await show("Setup");
    await fireEvent.pointerDown(await onStage("Setup"));
    await fireEvent.contextMenu(await onStage("Setup"));
    await pickFromMenu(/^Rename/);
    const box = await screen.findByRole<HTMLInputElement>("textbox", { name: "Name" });
    expect(box.closest('[role="treeitem"]')).toBeNull();
    box.value = "Start-up";
    await fireEvent.keyDown(box, { key: "Enter" });
    await waitFor(() => expect(map.asked("rename")).toEqual([{ id: 1, name: "Start-up" }]));
  });
});
