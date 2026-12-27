// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/svelte";
import { tick } from "svelte";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import RichText from "./RichText.svelte";
import type { Suggestion } from "./suggestions.ts";
import { layOutText, paste, selectAll } from "./testing.ts";
import type { TextEditor } from "./textEditor.svelte.ts";

const onchange = vi.fn<(markup: string) => void>();
let editor: TextEditor | undefined;
let names: Record<string, string>;

const values: Suggestion[] = [
  { code: "<A000,Dur1>", name: "Duration", owner: "", shown: "5" },
  { code: "<A000,DataA1>", name: "Damage", owner: "", shown: "40" },
];

beforeEach(() => {
  layOutText();
  onchange.mockClear();
  editor = undefined;
  names = {};
});
afterEach(cleanup);

function show(markup: string, more: { oneLine?: boolean; limit?: number } = {}) {
  const result = render(RichText, {
    markup,
    label: "Tooltip",
    limit: null,
    chipOf: (code: string) => ({ label: names[code] ?? code, title: code }),
    suggest: (asked: string) => values.filter(({ name }) => name.toLowerCase().includes(asked)),
    onchange,
    onfocus: () => {},
    onthere: (made: TextEditor) => {
      editor = made;
      return () => {};
    },
    ...more,
  });
  return { ...result, box: screen.getByRole("textbox", { name: "Tooltip" }) };
}
const last = () => onchange.mock.lastCall?.[0];
const key = (box: HTMLElement, key: string) => fireEvent.keyDown(box, { key });

describe("a text", () => {
  it("shows its colours, its lines and its placeholders by name", () => {
    names["<A000,Dur1>"] = "Duration 1 = 5";
    const { box } = show("Lasts |cffffcc00<A000,Dur1>|r|nseconds");
    const chip = box.querySelector<HTMLElement>("[data-code]");
    expect([chip?.textContent, chip?.title]).toEqual(["Duration 1 = 5", "<A000,Dur1>"]);
    expect(chip?.closest<HTMLElement>("[data-color]")?.style.color).toBe("rgb(255, 204, 0)");
    expect(box.querySelectorAll("br").length).toBeGreaterThan(0);
    expect(onchange).not.toHaveBeenCalled();
  });

  it("takes a paste as the game's markup, in the place of what is selected", async () => {
    const { box } = show("Hello world");
    await selectAll(box);
    await paste(box, "|cffff0000Red|r|nline");
    expect(last()).toBe("|cffff0000Red|r|nline");
  });

  it("takes the lines of a paste as one when it is a title", async () => {
    const { box } = show("Hello", { oneLine: true });
    await selectAll(box);
    await paste(box, "a\nb|nc");
    expect(last()).toBe("a b c");
  });

  it("stays as it is at a paste without text, such as an image", async () => {
    const { box } = show("Hello world");
    await selectAll(box);
    await paste(box, "");
    expect([box.textContent, onchange.mock.calls.length]).toEqual(["Hello world", 0]);
  });

  it("starts a new line at Enter, as the text does already, and none in a title", async () => {
    const { box } = show("a\nb");
    await selectAll(box);
    await key(box, "Enter");
    expect(last()).toBe("\n");
    cleanup();
    onchange.mockClear();
    const title = show("ab", { oneLine: true });
    await selectAll(title.box);
    await key(title.box, "Enter");
    expect(onchange).not.toHaveBeenCalled();
  });

  it("gets no longer than its limit, but can be shortened when it is", async () => {
    const { box } = show("12345678", { limit: 5 });
    await selectAll(box);
    await paste(box, "123456789");
    expect(onchange).not.toHaveBeenCalled();
    await paste(box, "1234567");
    expect(last()).toBe("1234567");
    await selectAll(box);
    await paste(box, "123");
    await paste(box, "456");
    expect(last()).toBe("123");
  });

  it("is another once it is given one, and says again what its placeholders are", async () => {
    const { box, rerender } = show("Lasts <A000,Dur1>");
    names["<A000,Dur1>"] = "Duration";
    await rerender({ chipOf: (code: string) => ({ label: names[code] ?? code, title: code }) });
    expect(box.textContent).toBe("Lasts Duration");
    await rerender({ markup: "Other" });
    expect(box.textContent).toBe("Other");
    expect(onchange).not.toHaveBeenCalled();
  });
});

describe("what is selected", () => {
  it("gets a colour, or none", async () => {
    const { box } = show("Footman");
    await selectAll(box);
    editor?.color("#FFCC00");
    expect(last()).toBe("|cffffcc00Footman|r");
    editor?.color(null);
    expect(last()).toBe("Footman");
  });
});

describe("a value put in", () => {
  it("is at the cursor", async () => {
    const { box } = show("Lasts");
    await selectAll(box);
    editor?.insert("<A000,Dur1>");
    expect(last()).toBe("<A000,Dur1>");
  });
});

describe("a /", () => {
  const options = () => screen.queryAllByRole("option").map((option) => option.textContent?.trim());
  const chosen = () => screen.getByRole("option", { selected: true }).title;

  it("lists the values, of which the arrows choose one and Enter puts it in", async () => {
    const { box } = show("Lasts");
    await selectAll(box);
    await paste(box, "Lasts /");
    await waitFor(() => expect(options()).toHaveLength(2));
    expect(options()[0]).toMatch(/Duration\s*<A000,Dur1>\s*5/);
    await key(box, "ArrowDown");
    await waitFor(() => expect(chosen()).toBe("Damage"));
    await key(box, "ArrowDown");
    await waitFor(() => expect(chosen()).toBe("Duration"));
    await key(box, "ArrowUp");
    await key(box, "Enter");
    expect(last()).toBe("Lasts <A000,DataA1>");
    await waitFor(() => expect(options()).toEqual([]));
  });

  it("lists what the words after it ask for, and puts in the one clicked", async () => {
    const { box } = show("");
    await selectAll(box);
    await paste(box, "/dam");
    await waitFor(() => expect(options()).toHaveLength(1));
    await fireEvent.pointerDown(screen.getByRole("option"));
    expect(last()).toBe("<A000,DataA1>");
  });

  it("is a / once Esc has closed its list, which leaves the dialog open", async () => {
    const { box } = show("");
    await selectAll(box);
    const outside = vi.fn();
    document.body.addEventListener("keydown", outside);
    await paste(box, "/");
    await waitFor(() => expect(options()).toHaveLength(2));
    await key(box, "Escape");
    expect(outside).not.toHaveBeenCalled();
    document.body.removeEventListener("keydown", outside);
    await tick();
    await paste(box, "d");
    expect([options(), last()]).toEqual([[], "/d"]);
  });
});
