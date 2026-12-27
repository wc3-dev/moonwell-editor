// @vitest-environment jsdom
import { cleanup, fireEvent, screen, waitFor, within } from "@testing-library/svelte";
import { flushSync } from "svelte";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { connect, type MapState, on, part } from "../bridge/index.ts";
import type { Notice, OpenMap, Place, Shell, Subject } from "../controls/index.ts";
import { showPage } from "../controls/testing.ts";
import { settings } from "../settings/index.ts";
import { useFolder } from "../settings/testing.ts";
import { files } from "./index.ts";
import { ImportsCore, useOf } from "./testing.ts";

const sword = "war3mapImported\\BTNSword.blp";
const shield = "war3mapImported\\BTNShield.blp";
const note = "war3mapImported\\Notes\\note.txt";
const hello = "Sound\\Hello.mp3";

let imports: ImportsCore;
let subject: Subject;
let map = $state.raw<OpenMap | null>(null);
let said: [string, Notice | undefined][];
let visited: Place[];
const showObject = vi.fn();
const show = vi.fn();

async function open(core = new ImportsCore(hello, shield, sword, note)): Promise<void> {
  imports = core;
  connect(imports.core);
  said = [];
  visited = [];
  let state: MapState = imports.state;
  on("map", "changed", (told) => {
    state = told;
    if (map) map = { ...map, state };
  });
  const info = await part("map").open({ path: "C:\\Maps\\Sample", discard: false });
  map = { id: 1, info, state };
  const shell = {
    get map() {
      return map;
    },
    say: (text: string, notice?: Notice) => said.push([text, notice]),
    keyOf: (command: string) => (command === "undo" ? "Ctrl Z" : ""),
    visit: (place: Place) => visited.push(place),
    show,
    showObject,
  } as unknown as Shell;
  subject = files(shell);
  showPage(subject.page, subject.dialogs);
  await waitFor(() => expect(rows().length + core.files.length).toBe(2 * core.files.length));
}

beforeEach(async () => {
  useFolder();
  vi.stubGlobal(
    "fetch",
    vi.fn(async () => new Response("Hello there")),
  );
  vi.stubGlobal(
    "ResizeObserver",
    class {
      observe() {}
      unobserve() {}
      disconnect() {}
    },
  );
  vi.spyOn(HTMLElement.prototype, "clientHeight", "get").mockReturnValue(600);
  vi.spyOn(HTMLElement.prototype, "clientWidth", "get").mockReturnValue(240);
  await open();
});

afterEach(() => {
  cleanup();
  map = null;
  vi.restoreAllMocks();
  vi.unstubAllGlobals();
  showObject.mockReset();
  show.mockReset();
  settings.confirm = true;
  expect(imports.core.unanswered).toEqual([]);
});

const table = () => screen.getByRole("listbox", { name: "Files" });
const rows = () => within(table()).queryAllByRole("option");
const row = (path: string) => within(table()).getByTitle(path);
const names = () => rows().map((each) => each.getAttribute("title"));
const chosen = () =>
  rows()
    .filter((each) => each.getAttribute("aria-selected") === "true")
    .map((each) => each.getAttribute("title"));
const folder = (name: RegExp) =>
  within(screen.getByRole("tree", { name: "Folders" })).getByRole("treeitem", { name });
const run = (id: string) => subject.commands.find((command) => command.id === id)?.run();
const ready = (id: string) =>
  subject.commands.find((command) => command.id === id)?.ready?.() ?? true;
const dialog = (name: RegExp | string) => screen.findByRole("dialog", { name });
const press = (within_: HTMLElement, name: string) =>
  fireEvent.click(within(within_).getByRole("button", { name }));

describe("the table", () => {
  it("shows the files of the folder open, and of those what is asked for", async () => {
    expect(names()).toEqual([shield, sword, hello, note]);
    await fireEvent.click(folder(/war3mapImported/));
    expect(names()).toEqual([shield, sword, note]);
    expect(visited.map(({ key }) => key)).toEqual(["war3mapimported"]);
    await fireEvent.input(screen.getByLabelText("Filter files"), { target: { value: "btn" } });
    expect(names()).toEqual([shield, sword]);
    screen.getByText("2 files · 2.0 KB");
    await fireEvent.click(screen.getByRole("button", { name: "Clear the filters" }));
    await fireEvent.click(folder(/All files/));
    await fireEvent.click(screen.getByRole("button", { name: "Type" }));
    expect(names()).toEqual([shield, sword, hello, note]);
  });

  it("has one file chosen, more with Ctrl and Shift, and moves on with the arrows", async () => {
    await fireEvent.click(row(sword));
    expect(chosen()).toEqual([sword]);
    await fireEvent.click(row(note), { shiftKey: true });
    expect(chosen()).toEqual([sword, hello, note]);
    await fireEvent.click(row(hello), { ctrlKey: true });
    expect(chosen()).toEqual([sword, note]);
    await fireEvent.keyDown(table(), { key: "ArrowUp" });
    expect(chosen()).toEqual([sword]);
    await fireEvent.keyDown(table(), { key: "ArrowDown", shiftKey: true });
    await fireEvent.keyDown(table(), { key: "ArrowDown", shiftKey: true });
    expect(chosen()).toEqual([sword, hello, note]);
    await fireEvent.keyDown(table(), { key: "Escape" });
    expect(chosen()).toEqual([]);
    run("selectAll");
    flushSync();
    expect(chosen()).toHaveLength(4);
  });

  it("does nothing with a file that it does not show", async () => {
    await fireEvent.click(row(sword));
    await fireEvent.input(screen.getByLabelText("Filter files"), { target: { value: "hello" } });
    expect([ready("deleteObject"), ready("exportFiles")]).toEqual([false, false]);
  });

  it("says why the files cannot be edited, and offers no edit then", async () => {
    cleanup();
    const core = new ImportsCore(sword);
    core.problem = "The list cannot be read.";
    await open(core);
    screen.getByText("The list cannot be read.");
    await fireEvent.click(row(sword));
    expect(["importFiles", "rename", "deleteObject", "exportFiles"].map(ready)).toEqual([
      false,
      false,
      false,
      true,
    ]);
  });
});

describe("importing", () => {
  it("takes what the user chooses into the folder open, and chooses it", async () => {
    await fireEvent.click(folder(/Sound/));
    imports.chosen = [{ source: "C:\\Bye.mp3", path: "Sound\\Bye.mp3" }];
    await run("importFiles");
    expect(imports.asked("imports.choose")).toEqual([
      { folder: false, into: "Sound", paths: null },
    ]);
    expect(imports.asked("imports.add")).toEqual([
      { files: [{ path: "Sound\\Bye.mp3", source: "C:\\Bye.mp3" }], replace: false },
    ]);
    await waitFor(() => expect(chosen()).toEqual(["Sound\\Bye.mp3"]));
    expect(said.at(-1)?.[0]).toBe("Imported 1 file");
  });

  it("asks for a path where the core has no window", async () => {
    imports.chosen = undefined;
    const importing = run("importFolder");
    const asks = await dialog("Import a folder");
    await fireEvent.input(within(asks).getByLabelText("Path on this computer"), {
      target: { value: " C:\\Icons " },
    });
    await press(asks, "Import");
    await importing;
    await waitFor(() => expect(names()).toContain("war3mapImported\\Icons"));
    expect(screen.queryByRole("dialog")).toBeNull();
  });

  it("asks what happens to those the map has already", async () => {
    const other = "war3mapImported\\BTNAxe.blp";
    imports.chosen = [sword, other].map((path) => ({ path, source: `C:\\${path}` }));
    const first = run("importFiles");
    await press(await dialog("Replace files in the map?"), "Cancel");
    await first;
    expect(imports.asked("imports.add")).toEqual([]);

    const second = run("importFiles");
    const asks = await dialog("Replace files in the map?");
    within(asks).getByText("The map has 1 of the files already:");
    await press(asks, "Leave them out");
    await second;
    expect(imports.asked("imports.add")).toEqual([
      { files: [{ path: other, source: `C:\\${other}` }], replace: false },
    ]);

    const third = run("importFiles");
    await press(await dialog("Replace files in the map?"), "Replace");
    await third;
    expect(imports.asked("imports.add").at(-1)).toMatchObject({ replace: true });
  });

  it("replaces one with a file of the same type alone", async () => {
    await fireEvent.click(row(sword));
    imports.chosen = [{ source: "C:\\a.mp3", path: "a.mp3" }];
    await run("replaceFile");
    expect(said.at(-1)?.[0]).toBe("The file has to be .blp too, not .mp3");
    imports.chosen = [{ source: "C:\\a.BLP", path: "a.BLP" }];
    await run("replaceFile");
    expect(imports.asked("imports.add")).toEqual([
      { files: [{ path: sword, source: "C:\\a.BLP" }], replace: true },
    ]);
  });
});

describe("for another page", () => {
  const kinds = [".wav", ".mp3"];

  it("files come in to the usual folder, and nothing else shows here than before", async () => {
    await fireEvent.click(folder(/Sound/));
    const places = visited.length;
    imports.chosen = [{ source: "C:\\Bye.mp3", path: "war3mapImported\\Bye.mp3" }];
    expect(await subject.importer?.bring(kinds)).toEqual(["war3mapImported\\Bye.mp3"]);
    expect(imports.asked("imports.choose")).toEqual([
      { folder: false, into: "war3mapImported", paths: null, extensions: kinds },
    ]);
    expect(names()).toEqual([hello]);
    expect(visited.length).toBe(places);
  });

  it("the user is asked, and may give up", async () => {
    imports.chosen = undefined;
    const first = subject.importer?.bring(kinds);
    await press(await dialog("Import a file"), "Cancel");
    expect(await first).toEqual([]);

    imports.chosen = [{ source: "C:\\Hello.mp3", path: hello }];
    const second = subject.importer?.bring(kinds);
    await press(await dialog("Replace files in the map?"), "Leave them out");
    expect(await second).toEqual([]);

    imports.chosen = [];
    expect(await subject.importer?.bring(kinds)).toEqual([]);
    expect(said.at(-1)).toEqual(["The file has to be one of .wav, .mp3", { warn: true }]);
  });

  it("one of the game's gets another in its place, of any kind that the page takes", async () => {
    imports.chosen = [{ source: "C:\\a.wav", path: "a.wav" }];
    expect(await subject.importer?.replace("Sound/Horn.flac", kinds)).toBe(true);
    expect(imports.asked("imports.add")).toEqual([
      { files: [{ path: "Sound\\Horn.flac", source: "C:\\a.wav" }], replace: true },
    ]);
    imports.chosen = null;
    expect(await subject.importer?.replace("Sound/Horn.flac", kinds)).toBe(false);
  });
});

describe("a file chosen", () => {
  it("gets another name, folder, mode and language in the inspector, and stays chosen", async () => {
    await fireEvent.click(row(sword));
    const type = async (label: string, value: string) => {
      const box = screen.getByLabelText(label);
      await fireEvent.input(box, { target: { value } });
      await fireEvent.keyDown(box, { key: "Enter" });
    };
    await type("Name", "BTNAxe.blp");
    await waitFor(() => expect(chosen()).toEqual(["war3mapImported\\BTNAxe.blp"]));
    await type("Folder", "/Icons/New/");
    await waitFor(() => expect(chosen()).toEqual(["Icons\\New\\BTNAxe.blp"]));
    await fireEvent.click(screen.getByLabelText("Only the teen version"));
    await waitFor(() =>
      expect(imports.asked("imports.move")).toEqual([
        { files: [{ path: sword, name: "war3mapImported\\BTNAxe.blp" }] },
        { files: [{ path: "war3mapImported\\BTNAxe.blp", name: "Icons\\New\\BTNAxe.blp" }] },
        { files: [{ path: "Icons\\New\\BTNAxe.blp", teen: true }] },
      ]),
    );
  });

  it("gets only the name that was typed for it, also when the next file has one by then", async () => {
    const box = () => screen.getByLabelText("Name");
    await fireEvent.click(row(sword));
    await fireEvent.input(box(), { target: { value: "One.blp" } });
    await fireEvent.click(row(hello));
    await fireEvent.input(box(), { target: { value: "Bye.mp3" } });
    await fireEvent.keyDown(box(), { key: "Enter" });
    await new Promise((done) => setTimeout(done, 200));
    expect(imports.asked("imports.move")).toEqual([
      { files: [{ path: sword, name: "war3mapImported\\One.blp" }] },
      { files: [{ path: hello, name: "Sound\\Bye.mp3" }] },
    ]);
  });

  it("keeps the text that was refused, and says why", async () => {
    await fireEvent.click(row(sword));
    const box = screen.getByLabelText("Name");
    await fireEvent.input(box, { target: { value: "BTNShield.blp" } });
    await fireEvent.keyDown(box, { key: "Enter" });
    await waitFor(() => expect(box.getAttribute("aria-invalid")).toBe("true"));
    expect(said.at(-1)).toEqual([`The map has ${shield} already.`, { warn: true }]);
  });

  it("is renamed in the table, and says what still has the old path", async () => {
    imports.behind = [useOf({ user: "script", name: "", field: "Line 12", kind: null, id: null })];
    await fireEvent.click(row(sword));
    run("rename");
    const box = await screen.findByLabelText("New name of BTNSword.blp");
    await fireEvent.input(box, { target: { value: "BTNAxe.blp" } });
    await fireEvent.keyDown(box, { key: "Enter" });
    const tells = await dialog("Some places name the old path");
    within(tells).getByText("Script");
    within(tells).getByText("Line 12");
    expect(names()).toContain("war3mapImported\\BTNAxe.blp");
  });

  it("shows what names it, and goes there", async () => {
    imports.uses[sword] = [useOf(), useOf({ user: "screen", name: "Loading screen", field: "" })];
    await fireEvent.click(row(sword));
    await fireEvent.click(await screen.findByRole("button", { name: /Footman/ }));
    expect(showObject).toHaveBeenCalledWith("unit", "hfoo");
    expect(screen.queryByRole("button", { name: /Loading screen/ })).toBeNull();
  });

  it("shows itself, whatever the graphics mode has in its place", async () => {
    cleanup();
    await open(new ImportsCore(sword, "Icons\\one.png", note));
    const pictures = () => {
      const all = [...document.querySelectorAll("img")].map(({ src }) => new URL(src));
      return all.map(({ pathname, searchParams }) => [
        pathname,
        searchParams.get("path"),
        searchParams.get("exact"),
        searchParams.get("mode"),
      ]);
    };
    // The browser shows a PNG as it is, and the core makes one of the others.
    const png = ["/assets/file", "Icons\\one.png", "true", null];
    const blp = ["/assets/icon", sword, "true", null];
    expect(pictures()).toEqual([blp, png]);
    await fireEvent.click(row("Icons\\one.png"));
    await screen.findByAltText("Preview");
    expect(pictures()).toEqual([blp, png, png]);

    await fireEvent.click(row(note));
    await screen.findByText("Hello there");
    const [asked] = vi.mocked(fetch).mock.lastCall ?? [];
    expect(new URL(`${asked}`).searchParams.get("exact")).toBe("true");
  });

  it("shows the start of a text", async () => {
    await fireEvent.click(row(note));
    await screen.findByText("Hello there");
  });
});

describe("taking files out", () => {
  it("asks first, with what names them, and goes on to the next one", async () => {
    imports.uses[sword] = [useOf(), useOf()];
    await fireEvent.click(row(sword));
    run("deleteObject");
    const asks = await dialog("Remove BTNSword.blp?");
    within(asks).getByText("1 place names what is removed, and will not find it any more:");
    await press(asks, "Remove");
    await waitFor(() => expect(names()).toEqual([shield, hello, note]));
    expect(said.at(-1)?.[0]).toBe("Removed 1 file · Ctrl Z brings it back");
    expect(chosen()).toEqual([hello]);
  });

  it("asks nothing when the settings say so", async () => {
    settings.confirm = false;
    await fireEvent.click(row(sword));
    run("deleteObject");
    await waitFor(() => expect(names()).not.toContain(sword));
    expect(screen.queryByRole("dialog")).toBeNull();
  });

  it("writes them to where the user says", async () => {
    await fireEvent.click(row(sword));
    await fireEvent.click(row(shield), { ctrlKey: true });
    await run("exportFiles");
    expect(imports.asked("imports.export")).toEqual([{ paths: [shield, sword], folder: null }]);
    expect(said.at(-1)?.[0]).toBe("Exported 2 files to C:\\Out\\2");
  });
});

describe("a folder", () => {
  /** What a drag of rows carries. */
  const dataOf = () => {
    const held = new Map<string, string>();
    return {
      setData: (type: string, value: string) => held.set(type, value),
      get types() {
        return [...held.keys()];
      },
    };
  };

  it("leaves the keys of back and forward to the window", async () => {
    const tree = screen.getByRole("tree", { name: "Folders" });
    await fireEvent.click(folder(/war3mapImported/));
    // True when nothing took the key.
    expect(await fireEvent.keyDown(tree, { key: "ArrowLeft", altKey: true })).toBe(true);
    folder(/Notes/);
    expect(await fireEvent.keyDown(tree, { key: "ArrowLeft" })).toBe(false);
  });

  it("goes to its first and its last folder with Home and End", async () => {
    const tree = screen.getByRole("tree", { name: "Folders" });
    const folders = within(tree).getAllByRole("treeitem");
    await fireEvent.keyDown(tree, { key: "End" });
    expect(folders.at(-1)?.ariaSelected).toBe("true");
    await fireEvent.keyDown(tree, { key: "Home" });
    expect(folders[0]?.ariaSelected).toBe("true");
  });

  it("takes the files dragged to it", async () => {
    await fireEvent.click(row(sword));
    await fireEvent.click(row(shield), { ctrlKey: true });
    const dataTransfer = dataOf();
    await fireEvent.dragStart(row(sword), { dataTransfer });
    const all = folder(/All files/);
    expect(await fireEvent.dragOver(all, { dataTransfer })).toBe(true);
    const target = folder(/Sound/);
    expect(await fireEvent.dragOver(target, { dataTransfer })).toBe(false);
    await fireEvent.drop(target, { dataTransfer });
    await waitFor(() =>
      expect(names()).toEqual(["Sound\\BTNShield.blp", "Sound\\BTNSword.blp", hello, note]),
    );
    expect(imports.asked("imports.move")).toHaveLength(1);
    expect(chosen()).toHaveLength(2);
  });

  it("keeps only the files chosen that were, and the arrows go on from them", async () => {
    await fireEvent.click(folder(/war3mapImported/));
    await fireEvent.click(row(sword));
    await fireEvent.contextMenu(folder(/war3mapImported/));
    await fireEvent.click(await screen.findByRole("menuitem", { name: "Rename" }));
    const box = await screen.findByLabelText("New name of war3mapImported");
    await fireEvent.input(box, { target: { value: "Icons" } });
    await fireEvent.keyDown(box, { key: "Enter" });
    await waitFor(() => expect(names()).toHaveLength(3));
    await waitFor(() => expect(chosen()).toEqual(["Icons\\BTNSword.blp"]));

    await fireEvent.click(folder(/All files/));
    await fireEvent.click(row("Icons\\BTNSword.blp"));
    const dataTransfer = dataOf();
    await fireEvent.dragStart(row("Icons\\BTNSword.blp"), { dataTransfer });
    await fireEvent.drop(folder(/Sound/), { dataTransfer });
    const moved = "Sound\\BTNSword.blp";
    await waitFor(() => expect(chosen()).toEqual([moved]));
    await new Promise((done) => setTimeout(done, 20));
    const at = names().indexOf(moved);
    await fireEvent.keyDown(table(), { key: "ArrowDown" });
    expect(chosen()).toEqual([names()[at + 1]]);
  });

  it("gets another name with all that is in it, and stays open", async () => {
    await fireEvent.click(folder(/Notes/));
    await fireEvent.contextMenu(folder(/war3mapImported/));
    await fireEvent.click(await screen.findByRole("menuitem", { name: "Rename" }));
    const box = await screen.findByLabelText("New name of war3mapImported");
    await fireEvent.input(box, { target: { value: "Icons" } });
    await fireEvent.keyDown(box, { key: "Enter" });
    await waitFor(() =>
      expect(names()).toEqual([
        "Icons\\BTNShield.blp",
        "Icons\\BTNSword.blp",
        "Icons\\Notes\\note.txt",
      ]),
    );
    // As an undo does.
    imports.rename("Icons\\", "war3mapImported\\");
    await waitFor(() => expect(names()).toHaveLength(4));
    expect(folder(/All files/).getAttribute("aria-selected")).toBe("true");
  });
});

describe("the subject", () => {
  it("knows how many files the map has, and how many edits are not saved", async () => {
    expect(subject.facts?.()).toEqual([{ name: "Imported files", value: "4 files · 4.0 KB" }]);
    expect(subject.changed?.(imports.state)).toBe("");
    settings.confirm = false;
    await fireEvent.click(row(sword));
    run("deleteObject");
    await waitFor(() => expect(subject.changed?.(imports.state)).toBe("1 file edit"));
  });
});
