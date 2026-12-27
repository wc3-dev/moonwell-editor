// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/svelte";
import { afterEach, expect, it, vi } from "vitest";
import FoundList from "./FoundList.svelte";

afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
});

it("has the first one found in view, which Enter takes, and stays where it is for the same ones", async () => {
  vi.spyOn(HTMLElement.prototype, "clientHeight", "get").mockReturnValue(220);
  const items = Array.from({ length: 300 }, (_, at) => ({ key: `${at}`, name: `Function ${at}` }));
  const ontake = vi.fn();
  const props = { label: "Actions", finds: "Find", none: "", at: "", onclick: vi.fn(), ontake };
  const { rerender } = render(FoundList, { props: { ...props, text: "", items } });
  const list = screen.getByRole("listbox");
  const scrollTo = async (top: number) => {
    list.scrollTop = top;
    await fireEvent.scroll(list);
  };
  await scrollTo(1100);
  await rerender({ items: items.map((each) => ({ ...each })) });
  expect(list.scrollTop).toBe(1100);

  const found = items.filter(({ name }) => name.startsWith("Function 1"));
  await rerender({ text: "Function 1", items: found });
  await fireEvent.keyDown(screen.getByPlaceholderText("Find"), { key: "Enter" });
  expect(ontake).toHaveBeenCalledWith("1");
  expect(list.scrollTop).toBe(0);
});
