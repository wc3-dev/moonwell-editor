// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/svelte";
import { afterEach, expect, it, vi } from "vitest";
import PickList from "./PickList.svelte";

afterEach(cleanup);

it("picks the first and the last with Home and End, also with none picked", async () => {
  const items = ["a", "b", "c", "d"].map((key) => ({ key, name: key.toUpperCase() }));
  const onpick = vi.fn();
  const { rerender } = render(PickList, { label: "Types", items, picked: "", onpick });
  const press = (key: string) => fireEvent.keyDown(screen.getByRole("listbox"), { key });
  await press("End");
  await press("Home");
  await rerender({ picked: "c" });
  await press("End");
  await press("Home");
  await press("ArrowDown");
  expect(onpick.mock.calls.flat()).toEqual(["d", "a", "d", "a", "d"]);
});
