// @vitest-environment jsdom
import { cleanup, fireEvent, screen, waitFor } from "@testing-library/svelte";
import { afterEach, describe, expect, it } from "vitest";
import { answered } from "../bridge/testing.ts";
import type { Command } from "../controls/index.ts";
import { aSubject, command, press, showWindow } from "./testing.ts";

afterEach(cleanup);

const palette = () => screen.queryByPlaceholderText("Type a command…");
const listed = () => screen.queryAllByRole("option").map((row) => row.textContent?.trim() ?? "");
const pressItsKey = () => press("P", { ctrlKey: true, shiftKey: true });

async function open(): Promise<HTMLElement> {
  await pressItsKey();
  return screen.findByPlaceholderText("Type a command…");
}

async function type(text: string): Promise<void> {
  await fireEvent.input(palette() as HTMLElement, { target: { value: text } });
}

/** A map is open, on a page with these commands. */
async function withMap(...commands: Command[]) {
  const subjects = [
    aSubject("showTerrain", "Terrain Editor", ...commands),
    aSubject("showObjects", "Object Editor"),
  ];
  const window = await showWindow({ "map.undo": () => answered(true) }, undefined, subjects);
  await window.shell.session.open("A");
  return window;
}

describe("the command palette", () => {
  it("opens with its key, with the cursor in its box, and closes with it", async () => {
    await withMap();
    const box = await open();
    expect(document.activeElement).toBe(box);
    await pressItsKey();
    await waitFor(() => expect(palette()).toBeNull());
  });

  it("closes with Esc or a click beside it", async () => {
    await withMap();
    await open();
    await press("Escape");
    await waitFor(() => expect(palette()).toBeNull());
    await open();
    await fireEvent.click(screen.getByRole("dialog").previousElementSibling as Element);
    await waitFor(() => expect(palette()).toBeNull());
  });

  it("closes once the open map asks something, which is not to be under it", async () => {
    const { shell } = await withMap();
    await open();
    shell.session.question = { about: "reload" };
    await waitFor(() => expect(palette()).toBeNull());
    expect(screen.getByRole("dialog")).toBeTruthy();
    expect(shell.session.question).toEqual({ about: "reload" });
  });

  it("lists what can run, with its key, and neither itself nor the page that shows", async () => {
    await withMap(command("nextGrid", "G"));
    await open();
    expect(listed()).toEqual([
      "Save Map Ctrl S",
      "Save Map As… Ctrl Shift S",
      "Undo Ctrl Z",
      "Redo Ctrl Y",
      "Does nextGrid G",
      "Toggle All Panels F11",
      "Preferences Ctrl ,",
      "Hotkeys and Mouse F1",
      "New Map… Ctrl N",
      "New Campaign…",
      "Create Composite Map…",
      "Open Map… Ctrl O",
      "Open Folder… Ctrl Shift O",
      "Open Campaign…",
      "Close Map",
      "Reload Map from Disk",
      "Open Error Log Folder",
      "About Moonwell Editor",
      "Show Object Editor",
      "Next Page Ctrl Tab",
      "Previous Page Ctrl Shift Tab",
    ]);
  });

  it("narrows the list by the letters of a name, and says when none is left", async () => {
    await withMap();
    await open();
    await type("shobj");
    await waitFor(() => expect(listed()).toEqual(["Show Object Editor"]));
    await type("zzzz");
    await screen.findByText("No command matches.");
  });

  it("has the name that fits best first, whatever the order of the commands, also once more fit again", async () => {
    const { shell } = await showWindow({}, undefined, [
      aSubject("showScripts", "Script Editor"),
      aSubject("showTerrain", "Terrain Editor"),
      aSubject("showAi", "AI Editor"),
    ]);
    await shell.session.open("A");
    await open();
    await type("open");
    await waitFor(() => expect(listed()[0]).toBe("Open Map… Ctrl O"));
    await type("zzzz");
    await screen.findByText("No command matches.");
    await type("show ai editor");
    await waitFor(() => expect(listed()).toEqual(["Show AI Editor", "Show Terrain Editor"]));
    await press("Enter");
    expect(shell.page?.name).toBe("AI Editor");
  });

  it("takes its own key as a letter when that is one", async () => {
    const { shell } = await showWindow(
      {},
      { settings: '{"editor.alphaNotice": false}', hotkeys: '{"commandPalette": ["P"]}' },
    );
    await press("p");
    await screen.findByPlaceholderText("Type a command…");
    await press("p");
    expect(shell.dialog).toBe("palette");
  });

  it("tells two commands with the same name apart", async () => {
    const ran: string[] = [];
    const copies = ["copy", "copyObject"].map((id) => ({
      ...command(id),
      name: "Copy",
      run: () => ran.push(id),
    }));
    await withMap(...copies);
    await open();
    await type("copy");
    await waitFor(() => expect(listed()).toEqual(["Copy", "Copy"]));
    const picked = () =>
      screen.getAllByRole("option").map((row) => row.hasAttribute("data-selected"));
    await waitFor(() => expect(picked()).toEqual([true, false]));
    await press("ArrowDown");
    expect(picked()).toEqual([false, true]);
    await press("Enter");
    expect(ran).toHaveLength(1);
  });

  it("runs the first with Enter, or the one the arrow keys pick", async () => {
    const { shell, asked } = await withMap();
    await open();
    await type("object editor");
    await waitFor(() => expect(listed()).toHaveLength(1));
    await press("Enter");
    expect(shell.page?.name).toBe("Object Editor");
    await waitFor(() => expect(palette()).toBeNull());

    await open();
    await press("ArrowDown");
    await press("ArrowDown");
    await press("Enter");
    await waitFor(() => expect(asked("map.undo")).toHaveLength(1));
  });

  it("gives the focus back before the command runs, so one that moves it keeps it", async () => {
    const [box, other] = [document.createElement("input"), document.createElement("input")];
    document.body.append(box, other);
    const filter = { ...command("filterFields"), run: () => other.focus() };
    await withMap(filter);
    box.focus();
    await open();
    await press("Escape");
    expect(document.activeElement).toBe(box);
    await open();
    await fireEvent.click(await screen.findByRole("option", { name: /filterFields/ }));
    expect(document.activeElement).toBe(other);
    box.remove();
    other.remove();
  });

  it("does not give it back to a button, whose ring would show", async () => {
    await withMap();
    const menu = screen.getByRole("button", { name: "File" });
    menu.focus();
    await open();
    await press("Escape");
    expect(document.activeElement).not.toBe(menu);
  });

  it("keeps Tab, and leaves the keys of the editor alone while it is open", async () => {
    const { asked } = await withMap();
    await open();
    expect(await press("Tab")).toBe(false);
    await press(",", { ctrlKey: true });
    expect(screen.queryByRole("dialog", { name: "Settings" })).toBeNull();
    expect(asked("map.save")).toEqual([]);
  });

  it("opens from a box, and not over a popup", async () => {
    await withMap();
    const box = document.body.appendChild(document.createElement("input"));
    box.focus();
    await open();
    await press("Escape");
    const popup = document.body.appendChild(document.createElement("div"));
    popup.setAttribute("data-popup", "");
    popup.append(box);
    box.focus();
    await pressItsKey();
    expect(palette()).toBeNull();
    popup.remove();
  });
});
