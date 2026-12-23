// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/svelte";
import { tick } from "svelte";
import { afterEach, describe, expect, it } from "vitest";
import type { TreeEntry } from "../bridge/index.ts";
import Tree from "./Tree.svelte";

afterEach(cleanup);

const entry = (id: string, folder: string): TreeEntry => ({
  id,
  baseId: null,
  name: `Unit ${id}`,
  suffix: "",
  path: [folder],
  changed: false,
  icon: "",
  iconModes: null,
  hidden: false,
});
const many = Array.from({ length: 2000 }, (_, at) =>
  entry(`u${String(at).padStart(3, "0")}`, "Human"),
);
const entries = [...many, entry("ogru", "Orc")];

function show(
  given: { selected?: string | null; entries?: TreeEntry[] | null; problem?: string } = {},
) {
  const picked: string[] = [];
  const props = {
    kind: "unit" as const,
    entries,
    problem: "",
    selected: null,
    filter: "",
    onpick: (id: string) => picked.push(id),
    ...given,
  };
  const { rerender } = render(Tree, props);
  return { picked, change: (more: Partial<typeof props>) => rerender({ ...props, ...more }) };
}

const tree = () => screen.getByRole("tree");
const shown = () => screen.queryAllByRole("treeitem").map((item) => item.textContent);
const group = (name: RegExp) => screen.getByRole("button", { name });

describe("the tree", () => {
  it("draws only the rows in view, of thousands", async () => {
    show();
    expect(shown()).toHaveLength(0);
    await fireEvent.click(group(/^Human/));
    // 600 pixels of 22 for each row, and 12 rows beyond them; two of them are the groups.
    expect(shown()).toHaveLength(Math.ceil(600 / 22) + 12 - 2);

    tree().scrollTop = 1000 * 22;
    await fireEvent.scroll(tree());

    expect(shown()).toHaveLength(Math.ceil(600 / 22) + 2 * 12);
    expect(shown()[0]).toContain("u986");
  });

  it("opens the folders of an object picked elsewhere and scrolls to it, once", async () => {
    const { change } = show();
    await change({ selected: "u900" });
    await tick();
    const { scrollTop } = tree();
    // Row 902, as two groups are above it, in the middle of 600 pixels.
    expect(scrollTop).toBe(902 * 22 - 300);
    await fireEvent.scroll(tree());
    expect(screen.getByRole("treeitem", { selected: true }).textContent).toContain("u900");

    // A group the user closes stays closed when the tree is read again after an edit.
    tree().scrollTop = 0;
    await fireEvent.scroll(tree());
    await fireEvent.click(group(/^Human/));
    await change({ selected: "u900", entries: [...entries] });
    await tick();
    expect(shown()).toHaveLength(0);
  });

  it("goes to the next object with the arrow keys, which it keeps the focus for", async () => {
    const { picked, change } = show({ selected: "u000" });
    await tick();
    await fireEvent.click(screen.getByRole("treeitem", { selected: true }));
    expect(document.activeElement).toBe(tree());

    await fireEvent.keyDown(tree(), { key: "ArrowDown" });
    await change({ selected: "u001" });
    await fireEvent.keyDown(tree(), { key: "ArrowUp" });
    await fireEvent.keyDown(tree(), { key: "Home" });

    expect(picked).toEqual(["u000", "u001", "u000"]);
  });

  it("filters by name or id, and Esc clears it", async () => {
    show();
    const filter = screen.getByLabelText("Filter the tree") as HTMLInputElement;
    await fireEvent.input(filter, { target: { value: "ogru" } });
    expect(shown()).toHaveLength(1);
    await fireEvent.input(filter, { target: { value: "nothing" } });
    expect(screen.getByText("Nothing matches “nothing”.")).toBeTruthy();

    await fireEvent.keyDown(filter, { key: "Escape" });

    expect(filter.value).toBe("");
    expect(screen.queryByText(/Nothing matches/)).toBeNull();
  });

  it("says that it loads, or why it could not", async () => {
    const { change } = show({ entries: null });
    expect(screen.getByText("Loading the tree…")).toBeTruthy();
    await change({ entries: null, problem: "No map is open." });
    expect(screen.getByText("No map is open.")).toBeTruthy();
    expect(screen.queryByText("Loading the tree…")).toBeNull();
  });
});
