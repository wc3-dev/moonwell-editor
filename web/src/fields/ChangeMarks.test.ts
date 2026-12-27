// @vitest-environment jsdom
import { cleanup, render } from "@testing-library/svelte";
import { tick } from "svelte";
import { afterEach, expect, it, vi } from "vitest";
import ChangeMarks from "./ChangeMarks.svelte";
import type { FieldPanel } from "./panel.svelte.ts";

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

/** The fields in a list, of which one is changed, and what was observed since it stopped. */
function show(height: number) {
  const late: Element[] = [];
  let stopped = false;
  vi.stubGlobal(
    "ResizeObserver",
    class {
      observe = (element: Element) => stopped && late.push(element);
      disconnect = () => {
        stopped = true;
      };
    },
  );
  const list = document.createElement("div");
  list.innerHTML = "<section data-changed>Life</section>";
  Object.defineProperty(list, "scrollHeight", { value: height });
  const panel = { list, categories: [{}] } as unknown as FieldPanel;
  return { late, ...render(ChangeMarks, { panel }) };
}

it("the marks are observed no more once they are gone before the fields are there", async () => {
  const { late, unmount } = show(100);
  unmount();
  await tick();
  await tick();
  expect(late).toEqual([]);
});

it("there are none in a list without a height", async () => {
  const { container, unmount } = show(0);
  await tick();
  await tick();
  expect(container.querySelectorAll("button")).toHaveLength(0);
  unmount();
  const tall = show(100);
  await tick();
  await tick();
  expect(tall.container.querySelectorAll("button")).toHaveLength(1);
});
