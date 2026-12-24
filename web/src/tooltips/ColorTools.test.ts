// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/svelte";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { remembered } from "../settings/index.ts";
import { useFolder } from "../settings/testing.ts";
import ColorTools from "./ColorTools.svelte";

const oncolor = vi.fn();

beforeEach(() => oncolor.mockClear());
afterEach(cleanup);

/** The tools, for a user who keeps these colours. */
function show(kept: unknown): void {
  useFolder({ state: JSON.stringify({ tooltipColours: kept }) });
  render(ColorTools, { oncolor });
}
const button = (name: RegExp) => screen.queryByRole("button", { name }) as HTMLElement;
const own = (color: string) => button(new RegExp(`^${color}: `));
const code = () => screen.findByRole<HTMLInputElement>("textbox", { name: "The colour's code" });
async function choose(color: string, item: string): Promise<void> {
  await fireEvent.contextMenu(own(color));
  await fireEvent.click(await screen.findByRole("menuitem", { name: item }));
}

describe("the colours of a text", () => {
  it("are the game's own, and none", async () => {
    show([]);
    await fireEvent.click(button(/^Gold/));
    await fireEvent.click(button(/no colour/));
    expect(oncolor.mock.calls).toEqual([["#ffcc00"], [null]]);
  });

  it("are the user's too, without what in the file is no colour", async () => {
    show(["#112233", "red", 3, "#ABCDEF"]);
    await fireEvent.click(own("#abcdef"));
    expect(oncolor).toHaveBeenCalledWith("#abcdef");
    expect(screen.queryByRole("textbox")).toBeNull();
    expect([own("#112233") !== null, own("red")]).toEqual([true, null]);
    cleanup();
    show("#112233");
    expect(own("#112233")).toBeNull();
  });
});

describe("a colour of the user's own", () => {
  it("is picked with +, which colours what is selected, and is kept", async () => {
    show(["#112233"]);
    await fireEvent.click(button(/^Add a colour/));
    const box = await code();
    expect(box.value).toBe("#112233");
    await fireEvent.input(box, { target: { value: "#445566" } });
    await fireEvent.keyDown(box, { key: "Enter" });
    await waitFor(() => expect(own("#445566")).toBeTruthy());
    expect(oncolor).toHaveBeenCalledWith("#445566");
    expect(remembered("tooltipColours")).toEqual(["#112233", "#445566"]);
  });

  it("is changed or removed from its menu", async () => {
    show(["#112233", "#778899"]);
    await choose("#112233", "Change colour…");
    const box = await code();
    await fireEvent.input(box, { target: { value: "#445566" } });
    await fireEvent.keyDown(box, { key: "Enter" });
    await waitFor(() => expect(own("#445566")).toBeTruthy());
    expect(oncolor).not.toHaveBeenCalled();
    await choose("#778899", "Remove colour");
    await waitFor(() => expect(own("#778899")).toBeNull());
    expect(remembered("tooltipColours")).toEqual(["#445566"]);
  });

  it("can be added until there are eight", () => {
    show(Array.from({ length: 9 }, (_, at) => `#00000${at}`));
    expect([own("#000007") !== null, own("#000008"), button(/^Add a colour/)]).toEqual([
      true,
      null,
      null,
    ]);
  });
});
