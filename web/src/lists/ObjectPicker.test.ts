// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/svelte";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import type { TreeEntry } from "../bridge/index.ts";
import type { ObjectLists } from "./lists.svelte.ts";
import ObjectPicker from "./ObjectPicker.svelte";
import { type Listed, searchIn } from "./search.ts";
import { entryOf } from "./testing.ts";

const buffs = [
  entryOf("Bbsk", "Berserk", { path: ["Orc", "Buffs"] }),
  entryOf("Bblo", "Bloodlust", { path: ["Orc", "Buffs"] }),
  entryOf("B000", "Berserk Too", { baseId: "Bbsk", path: ["Custom", "Orc"] }),
];
const listed = (entry: TreeEntry): Listed => ({ kind: "buff", entry });
const lists = {
  search: (_kinds: unknown, text: string, most: number) => searchIn(buffs.map(listed), text, most),
  problem: () => "",
} as unknown as ObjectLists;

let anchor: HTMLButtonElement;
const onpick = vi.fn();
const onclose = vi.fn();

beforeEach(() => {
  anchor = document.body.appendChild(document.createElement("button"));
  vi.clearAllMocks();
  render(ObjectPicker, { props: { lists, kinds: ["buff"], anchor, onpick, onclose } });
});
afterEach(() => {
  cleanup();
  anchor.remove();
});

const box = () => screen.getByPlaceholderText("Search buffs by name or id…");
const rows = () => screen.queryAllByRole("option").map((row) => row.textContent?.trim());

it("has the cursor in its box, and lists nothing before something is typed", () => {
  expect(document.activeElement).toBe(box());
  expect(rows()).toEqual([]);
  expect(screen.queryByText("Nothing found.")).toBeNull();
});

it("picks what the arrows are on with Enter, and gives the focus back", async () => {
  await fireEvent.input(box(), { target: { value: "ber" } });
  await waitFor(() =>
    expect(rows()).toEqual(["Berserk Too Custom B000", "Berserk Orc · Buffs Bbsk"]),
  );
  await fireEvent.keyDown(box(), { key: "ArrowDown" });
  await fireEvent.keyDown(box(), { key: "Enter" });

  expect(onpick).toHaveBeenCalledWith(listed(buffs[0] as TreeEntry));
  expect(onclose).toHaveBeenCalled();
  expect(document.activeElement).toBe(anchor);
});

it("says when nothing is found", async () => {
  await fireEvent.input(box(), { target: { value: "zzz" } });
  await screen.findByText("Nothing found.");
});

it("picks nothing with the Enter that opened it and is still held", async () => {
  cleanup();
  const first = [listed(buffs[0] as TreeEntry)];
  anchor.focus();
  await fireEvent.keyDown(anchor, { key: "Enter" });
  render(ObjectPicker, { props: { lists, kinds: ["buff"], first, anchor, onpick, onclose } });
  await waitFor(() => expect(screen.getByRole("option", { selected: true })).toBeTruthy());
  await fireEvent.keyDown(document.activeElement as Element, { key: "Enter", repeat: true });
  expect(onpick).not.toHaveBeenCalled();
});
