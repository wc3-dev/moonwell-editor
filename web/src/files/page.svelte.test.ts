// @vitest-environment jsdom
import { cleanup, fireEvent, screen, waitFor, within } from "@testing-library/svelte";
import { flushSync } from "svelte";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { connect, filesChanged, type MapState, on, part } from "../bridge/index.ts";
import type { Notice, OpenMap, PageSubject, Place, Shell } from "../controls/index.ts";
import { showPage } from "../controls/testing.ts";
import { settings } from "../settings/index.ts";
import { useFolder } from "../settings/testing.ts";
import { files } from "./index.ts";
import { fileAt, ImportsCore, useOf } from "./testing.ts";

const sword = "war3mapImported\\BTNSword.blp";
const shield = "war3mapImported\\BTNShield.blp";
const note = "war3mapImported\\Notes\\note.txt";
const hello = "Sound\\Hello.mp3";

let imports: ImportsCore;
let subject: PageSubject;
let map = $state.raw<OpenMap | null>(null);
let opening = $state(false);
let said: [string, Notice | undefined][];
let visited: Place[];
const showObject = vi.fn();
const showSound = vi.fn();
const show = vi.fn();
const showTrigger = vi.fn();
/** The page that shows. */
let page: string;

async function open(core = new ImportsCore(hello, shield, sword, note)): Promise<void> {
  imports = core;
  connect(imports.core);
  said = [];
  visited = [];
  page = "showFiles";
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
    get opening() {
      return opening;
    },
    say: (text: string, notice?: Notice) => said.push([text, notice]),
    keyOf: (command: string) => (command === "undo" ? "Ctrl Z" : ""),
    visit: (place: Place) => visited.push(place),
    show,
    shows: (id: string) => id === page,
    showObject,
    showSound,
    usedBy: { find: vi.fn(), show: showTrigger },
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
  showSound.mockReset();
  show.mockReset();
  showTrigger.mockReset();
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
const wait = (ms: number) => new Promise((done) => setTimeout(done, ms));

/** Waits until a file is in the map, and the page has the list with it and has done all that follows on that. */
const cameIn = async () => {
  await waitFor(() => expect(said.map(([text]) => text)).toContain("Imported 1 file"), {
    timeout: 4000,
  });
  await wait(0);
};

/** A file as a drop hands it over. It takes some time to be read, or cannot be. */
const entry = (name: string, ms = 0, problem = "") => ({
  kind: "file",
  webkitGetAsEntry: () => ({
    name,
    isFile: true,
    isDirectory: false,
    file: (done: (file: File) => void, fail: (why: Error) => void) =>
      setTimeout(() => (problem ? fail(new Error(problem)) : done(new File(["a"], name))), ms),
  }),
});
const dropOn = (target: HTMLElement, ...items: ReturnType<typeof entry>[]) =>
  fireEvent.drop(target, { dataTransfer: { types: ["Files"], items } });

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

describe("the table", () => {
  it("shows the files of the folder open, and of those what is asked for", async () => {
    expect(names()).toEqual([shield, sword, hello, note]);
    await fireEvent.click(folder(/war3mapImported/));
    expect(names()).toEqual([shield, sword, note]);
    expect(visited.map(({ key }) => key)).toEqual(["war3mapimported"]);
    await fireEvent.input(screen.getByLabelText("Filter files"), { target: { value: "btn" } });
    expect(names()).toEqual([shield, sword]);
    screen.getByText("2 files · 2.0 KB");
    await fireEvent.click(screen.getByRole("button", { name: "Clear filters" }));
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

  it("goes to the last file by End and to the first by an arrow, with none picked", async () => {
    await fireEvent.keyDown(table(), { key: "End" });
    expect(chosen()).toEqual([names().at(-1)]);
    cleanup();
    await open();
    await fireEvent.keyDown(table(), { key: "ArrowDown" });
    expect(chosen()).toEqual([names()[0]]);
  });

  it("has no two choices of one name in a filter", async () => {
    cleanup();
    await open(new ImportsCore(sword, "_HD.w3mod\\a.txt", "_Locales\\deDE.w3mod\\a.txt"));
    const offered = async (name: string) => {
      const filter = screen.getByRole("combobox", { name });
      filter.focus();
      await fireEvent.keyDown(filter, { key: "Enter" });
      await wait(80);
      // jsdom has no sizes, so the list is hidden once it has its place.
      const options = screen.getAllByRole("option", { hidden: true });
      const texts = options
        .filter((each) => !table().contains(each))
        .map((each) => each.textContent?.trim());
      await fireEvent.keyDown(filter, { key: "Escape" });
      return texts;
    };
    expect(await offered("Language")).toEqual([
      "All languages",
      "No language of its own",
      "German (Germany)",
    ]);
    expect(await offered("Graphics")).toEqual([
      "All graphics",
      "No graphics of its own",
      "Reforged",
    ]);
  });

  it("has its headings over their columns when it is scrolled sideways", async () => {
    const headings = screen.getByRole("group", { name: "Sort files" }).parentElement;
    table().scrollLeft = 120;
    await fireEvent.scroll(table());
    expect(headings?.scrollLeft).toBe(120);
    // As the focus on a heading that is out of view does.
    if (headings) headings.scrollLeft = 30;
    if (headings) await fireEvent.scroll(headings);
    expect(table().scrollLeft).toBe(30);
  });

  it("opens the menu of what is chosen where it is in sight", async () => {
    imports.files = Array.from({ length: 300 }, (_, at) => fileAt(`many\\a${1000 + at}.txt`));
    imports.rename("many", "many"); // The page hears that the files are others.
    await waitFor(() => expect(names()[0]).toBe("many\\a1000.txt"));
    await fireEvent.click(row("many\\a1000.txt"));
    table().scrollTop = 4000;
    await fireEvent.scroll(table());
    await fireEvent.contextMenu(table(), { button: 0 });
    await screen.findByRole("menu");
    expect(table().scrollTop).toBe(0);
  });

  it("asks for the files again when it is shown and they could not be edited", async () => {
    cleanup();
    const core = new ImportsCore(sword);
    core.problem = "Another program has the list.";
    await open(core);
    await screen.findByText("Another program has the list.");
    // The core says that they are others, as it finds the list free with the next question.
    core.frees = true;
    await fireEvent.focus(window);
    await waitFor(() => expect(screen.queryByText("Another program has the list.")).toBeNull());
    const asked = imports.asked("imports.list").length;
    await fireEvent.focus(window);
    expect(imports.asked("imports.list")).toHaveLength(asked);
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
    const asks = await dialog("Import folder");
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
    await press(asks, "Skip");
    await second;
    expect(imports.asked("imports.add")).toEqual([
      { files: [{ path: other, source: `C:\\${other}` }], replace: false },
    ]);

    const third = run("importFiles");
    await press(await dialog("Replace files in the map?"), "Replace");
    await third;
    expect(imports.asked("imports.add").at(-1)).toMatchObject({ replace: true });
  });

  it("ends, and says so, once another map is open", async () => {
    await dropOn(table(), entry("One.blp", 60), entry("Two.blp"));
    await wait(20);
    if (map) map = { ...map, id: 2, info: { ...map.info, path: "C:\\Maps\\Other" } };
    await wait(200);
    expect(imports.asked("imports.add")).toEqual([]);
    expect(imports.asked("imports.upload")).toHaveLength(1);
    expect(said).toEqual([[expect.stringContaining("Nothing was imported"), { warn: true }]]);
  });

  it("ends too when the map is saved as another one while it asks", async () => {
    await dropOn(table(), entry("BTNSword.blp"));
    const asks = await dialog("Replace files in the map?");
    if (map) map = { ...map, info: { ...map.info, path: "C:\\Maps\\Other" } };
    await press(asks, "Replace");
    await wait(80);
    expect(imports.asked("imports.upload")).toEqual([]);
    expect(said).toHaveLength(1);
  });

  it("waits for a map that is on its way, and goes on when the open one stays", async () => {
    await dropOn(table(), entry("One.blp", 20));
    opening = true;
    await waitFor(() => expect(imports.asked("map.current").length).toBeGreaterThan(0));
    expect(imports.asked("imports.add")).toEqual([]);
    // The user gave up saving it as another one.
    opening = false;
    await waitFor(() => expect(chosen()).toEqual(["war3mapImported\\One.blp"]));
  });

  it("puts what is dropped on all files into the usual folder", async () => {
    await fireEvent.click(folder(/Sound/));
    await dropOn(folder(/All files/), entry("BTNAxe.blp"));
    await waitFor(() => expect(imports.asked("imports.add")).toHaveLength(1));
    expect(imports.asked("imports.add")).toEqual([
      { files: [{ path: "war3mapImported\\BTNAxe.blp", upload: 1 }], replace: false },
    ]);
  });

  it("goes to what came in, from another folder too", async () => {
    await fireEvent.click(folder(/Sound/));
    await dropOn(folder(/All files/), entry("BTNAxe.blp"));
    await waitFor(() => expect(chosen()).toEqual(["war3mapImported\\BTNAxe.blp"]));
    expect(visited.map(({ key }) => key)).toEqual(["sound", "war3mapimported"]);
  });

  it("leaves the places of another page alone that the user has gone to", async () => {
    await fireEvent.click(folder(/Sound/));
    await dropOn(folder(/All files/), entry("BTNAxe.blp", 40));
    page = "showObjects";
    await waitFor(() => expect(chosen()).toEqual(["war3mapImported\\BTNAxe.blp"]));
    expect(visited.map(({ key }) => key)).toEqual(["sound"]);
  });

  it("leaves the file chosen that is clicked meanwhile", async () => {
    await dropOn(table(), entry("One.blp", 40));
    await fireEvent.click(row(hello));
    await cameIn();
    expect(names()).toContain("war3mapImported\\One.blp");
    expect(chosen()).toEqual([hello]);
  });

  it("sends no half of a name that is typed as it ends, and leaves its box", async () => {
    await fireEvent.click(row(hello));
    await fireEvent.click(folder(/Sound/));
    await fireEvent.click(row(hello));
    await dropOn(folder(/All files/), entry("One.blp", 40));
    run("rename");
    const box = await screen.findByLabelText("New name of Hello.mp3");
    await wait(20);
    await fireEvent.input(box, { target: { value: "Good" } });
    await cameIn();
    expect(imports.asked("imports.add")).toHaveLength(1);
    expect(imports.asked("imports.move")).toEqual([]);
    expect(screen.getByLabelText("New name of Hello.mp3")).toBe(box);
  });

  it("leaves the box of a new name open in which nothing is typed yet", async () => {
    await fireEvent.click(folder(/Sound/));
    await fireEvent.click(row(hello));
    run("rename");
    const box = await screen.findByLabelText("New name of Hello.mp3");
    await dropOn(folder(/All files/), entry("One.blp", 40));
    await cameIn();
    expect(imports.asked("imports.add")).toHaveLength(1);
    expect(screen.getByLabelText("New name of Hello.mp3")).toBe(box);
  });

  it("keeps the question of one drop when another has something to say", async () => {
    await dropOn(table(), entry("Broken.blp", 60, "It cannot be read."));
    await dropOn(table(), entry("BTNSword.blp"));
    await dialog("Replace files in the map?");
    await wait(200);
    await press(await dialog("Replace files in the map?"), "Replace");
    await waitFor(() => expect(imports.asked("imports.add")).toHaveLength(2));
    await dialog("Not all files were imported");
    await fireEvent.keyDown(document.activeElement ?? document.body, { key: "Escape" });
    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
  });

  it("gives up what it asked of a map that is not open any more", async () => {
    imports.chosen = undefined;
    const importing = run("importFiles");
    await dialog("Import file");
    if (map) map = { ...map, id: 2, info: { ...map.info, path: "C:\\Maps\\Other" } };
    await importing;
    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    if (map) map = { ...map, id: 1 };
    flushSync();
    expect(screen.queryByRole("dialog")).toBeNull();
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
    await press(await dialog("Import file"), "Cancel");
    expect(await first).toEqual([]);

    imports.chosen = [{ source: "C:\\Hello.mp3", path: hello }];
    const second = subject.importer?.bring(kinds);
    await press(await dialog("Replace files in the map?"), "Skip");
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
      const box = screen.getByRole("textbox", { name: label });
      await fireEvent.input(box, { target: { value } });
      await fireEvent.keyDown(box, { key: "Enter" });
    };
    await type("Name", "BTNAxe.blp");
    await waitFor(() => expect(chosen()).toEqual(["war3mapImported\\BTNAxe.blp"]));
    await type("Folder", "/Icons/New/");
    await waitFor(() => expect(chosen()).toEqual(["Icons\\New\\BTNAxe.blp"]));
    await fireEvent.click(
      within(screen.getByRole("group", { name: "Teen" })).getByRole("button", { name: "Teen" }),
    );
    await waitFor(() =>
      expect(imports.asked("imports.move")).toEqual([
        { files: [{ path: sword, name: "war3mapImported\\BTNAxe.blp" }] },
        { files: [{ path: "war3mapImported\\BTNAxe.blp", name: "Icons\\New\\BTNAxe.blp" }] },
        { files: [{ path: "Icons\\New\\BTNAxe.blp", teen: true }] },
      ]),
    );
  });

  it("gets only the name that was typed for it, also when the next file has one by then", async () => {
    const box = () => screen.getByRole("textbox", { name: "Name" });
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

  it("leaves out the spaces around a name typed in the inspector", async () => {
    await fireEvent.click(row(sword));
    const box = screen.getByRole("textbox", { name: "Name" });
    await fireEvent.input(box, { target: { value: " BTNAxe.blp " } });
    await fireEvent.keyDown(box, { key: "Enter" });
    await waitFor(() => expect(imports.asked("imports.move")).toHaveLength(1));
    expect(imports.asked("imports.move")).toEqual([
      { files: [{ path: sword, name: "war3mapImported\\BTNAxe.blp" }] },
    ]);
  });

  it("gives way to the one that is clicked while its name is on its way", async () => {
    await fireEvent.click(row(sword));
    const box = screen.getByRole("textbox", { name: "Name" });
    box.focus();
    await fireEvent.input(box, { target: { value: "BTNAxe.blp" } });
    await fireEvent.click(row(hello));
    expect(chosen()).toEqual([hello]);
    await wait(80);
    expect(names()).toContain("war3mapImported\\BTNAxe.blp");
    expect(chosen()).toEqual([hello]);
  });

  it("stays chosen when it is clicked itself while its name is on its way", async () => {
    await fireEvent.click(row(sword));
    const box = screen.getByRole("textbox", { name: "Name" });
    await fireEvent.input(box, { target: { value: "BTNAxe.blp" } });
    await fireEvent.click(row(sword));
    await waitFor(() => expect(names()).toContain("war3mapImported\\BTNAxe.blp"));
    await wait(20);
    expect(chosen()).toEqual(["war3mapImported\\BTNAxe.blp"]);
  });

  it("leaves its refused name and folder behind when the next one is chosen", async () => {
    cleanup();
    await open(new ImportsCore("A\\one.txt", "A\\two.txt", "A\\three.txt", "B\\one.txt"));
    const box = (label: string) => screen.getByRole<HTMLInputElement>("textbox", { name: label });
    await fireEvent.click(row("A\\one.txt"));
    await fireEvent.input(box("Name"), { target: { value: "three.txt" } });
    // The refusal comes after the click.
    await fireEvent.click(row("A\\two.txt"));
    await waitFor(() => expect(said).toHaveLength(1));
    expect(box("Name").value).toBe("two.txt");

    await fireEvent.click(row("A\\one.txt"));
    await fireEvent.input(box("Folder"), { target: { value: "B" } });
    await fireEvent.blur(box("Folder"));
    await waitFor(() => expect(said).toHaveLength(2));
    expect(box("Folder").value).toBe("B");
    await fireEvent.click(row("A\\two.txt"));
    expect(box("Folder").value).toBe("A");
  });

  it("keeps what is typed in the next box when a name was taken", async () => {
    await fireEvent.click(row(sword));
    const name = screen.getByRole("textbox", { name: "Name" });
    await fireEvent.input(name, { target: { value: "One.blp" } });
    await fireEvent.blur(name);
    const box = screen.getByRole<HTMLInputElement>("textbox", { name: "Folder" });
    await fireEvent.input(box, { target: { value: "Ic" } });
    await wait(200);
    expect(chosen()).toEqual(["war3mapImported\\One.blp"]);
    expect(imports.asked("imports.move")).toHaveLength(1);
    expect(screen.getByRole<HTMLInputElement>("textbox", { name: "Folder" })).toBe(box);
    expect(box.value).toBe("Ic");
  });

  it("keeps what is typed when it went out of the folder open", async () => {
    await fireEvent.click(folder(/Notes/));
    await fireEvent.click(row(note));
    const folderBox = screen.getByRole("textbox", { name: "Folder" });
    await fireEvent.input(folderBox, { target: { value: "Icons" } });
    await fireEvent.blur(folderBox);
    const box = screen.getByRole<HTMLInputElement>("textbox", { name: "Name" });
    await fireEvent.input(box, { target: { value: "By" } });
    await waitFor(() => expect(chosen()).toEqual(["Icons\\note.txt"]));
    expect(screen.getByRole<HTMLInputElement>("textbox", { name: "Name" })).toBe(box);
    expect(box.value).toBe("By");
    await waitFor(() => expect(folder(/Icons/).getAttribute("aria-selected")).toBe("true"));
    expect(screen.getByRole("textbox", { name: "Name" })).toBe(box);
  });

  it("keeps the text that was refused, and says why", async () => {
    await fireEvent.click(row(sword));
    const box = screen.getByRole("textbox", { name: "Name" });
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

  it("comes into view once, and not with each edit of other files", async () => {
    imports.files = Array.from({ length: 300 }, (_, at) => fileAt(`many\\a${1000 + at}.txt`));
    imports.rename("many", "many"); // The page hears that the files are others.
    await waitFor(() => expect(names()[0]).toBe("many\\a1000.txt"));
    await fireEvent.click(row("many\\a1001.txt"));
    table().scrollTop = 4000;
    await fireEvent.scroll(table());
    imports.rename("many\\a1200", "many\\b1200");
    await wait(80);
    expect(table().scrollTop).toBe(4000);
  });

  it("shows the box of its new name when it is scrolled out of view", async () => {
    imports.files = Array.from({ length: 300 }, (_, at) => fileAt(`many\\a${1000 + at}.txt`));
    imports.rename("many", "many"); // The page hears that the files are others.
    await waitFor(() => expect(names()[0]).toBe("many\\a1000.txt"));
    await fireEvent.click(row("many\\a1000.txt"));
    table().scrollTop = 4000;
    await fireEvent.scroll(table());
    run("rename");
    await wait(80);
    await fireEvent.scroll(table()); // jsdom sends none itself when the list scrolls.
    expect(screen.queryAllByLabelText(/^New name of/)).toHaveLength(1);
    // Scrolled away again, the name is given up, and the table stays there.
    table().scrollTop = 4000;
    await fireEvent.scroll(table());
    await wait(20);
    expect(screen.queryAllByLabelText(/^New name of/)).toHaveLength(0);
    expect(table().scrollTop).toBe(4000);
  });

  it("goes to the trigger, the variable, the sound or the page of what names it", async () => {
    const plain = { field: "", kind: null };
    imports.uses[sword] = [
      useOf({ ...plain, user: "trigger", name: "Second", id: "2" }),
      useOf({ ...plain, user: "variable", name: "Icon", id: "7" }),
      useOf({ ...plain, user: "script", name: "Header", id: null }),
      useOf({ ...plain, user: "sound", name: "Horn", id: "3" }),
    ];
    await fireEvent.click(row(sword));
    for (const name of [/Second/, /Icon/, /Header/, /Horn/]) {
      await fireEvent.click(await screen.findByRole("button", { name }));
    }
    expect(showTrigger.mock.calls).toEqual([[2], [7]]);
    expect(showSound.mock.calls).toEqual([[3]]);
    expect(show.mock.calls).toEqual([["showTriggers"]]);
  });

  it("is read again only when it has changed itself", async () => {
    await fireEvent.click(row(hello));
    await waitFor(() => expect(fetch).toHaveBeenCalledTimes(1));
    filesChanged([sword]);
    await wait(80);
    expect(fetch).toHaveBeenCalledTimes(1);
    filesChanged([hello.toUpperCase()]);
    await waitFor(() => expect(fetch).toHaveBeenCalledTimes(2));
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

  it("names only what finds no other file at the path", async () => {
    const [hd, icon] = [`_HD.w3mod\\${sword.toUpperCase()}`, "Icons\\BTNFootman.blp"];
    imports.files = [hello, shield, sword, hd, icon].map((path) => fileAt(path));
    imports.rename("many", "many"); // The page hears that the files are others.
    await waitFor(() => expect(names()).toContain(hd));
    imports.uses[sword] = imports.uses[hd] = [useOf()];
    imports.uses[icon] = [useOf({ name: "Knight" })];
    imports.ofGame.add(icon);
    const ask = async (...paths: string[]) => {
      for (const path of paths) await fireEvent.click(row(path), { ctrlKey: path !== paths[0] });
      run("deleteObject");
      const asks = await dialog(/^Remove /);
      const text = asks.querySelector("p")?.textContent;
      await press(asks, "Cancel");
      return text;
    };
    const another = "What names it in the map finds another file at that path still.";
    expect([await ask(hd), await ask(icon), await ask(hd, icon)]).toEqual(Array(3).fill(another));
    expect(await ask(hd, sword, icon)).toMatch(/^1 place names/);
    expect(await ask(shield)).toBe("Nothing in the map names it by its path.");
  });

  it("asks once when the key was pressed twice before the dialog was there", async () => {
    await fireEvent.click(row(sword));
    run("deleteObject");
    run("deleteObject");
    // Until the core has answered both.
    await wait(40);
    await press(await dialog("Remove BTNSword.blp?"), "Remove");
    await waitFor(() => expect(names()).not.toContain(sword));
    expect(screen.queryByRole("dialog")).toBeNull();
    expect(imports.asked("imports.remove")).toHaveLength(1);
  });

  it("leaves the file chosen that is clicked meanwhile", async () => {
    settings.confirm = false;
    await fireEvent.click(row(sword));
    run("deleteObject");
    await fireEvent.click(row(shield));
    await wait(80);
    expect(names()).not.toContain(sword);
    expect(chosen()).toEqual([shield]);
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
    await press(screen.getByRole("complementary", { name: "File" }), "Export");
    await waitFor(() => expect(said).not.toEqual([]));
    expect(imports.asked("imports.export")).toEqual([{ paths: [shield, sword], folder: null }]);
    expect(said.at(-1)?.[0]).toBe("Exported 2 files to C:\\Out\\2");
  });
});

describe("a folder", () => {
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

  it("leaves the keys to the table after a drag to it", async () => {
    row(sword).focus(); // As the press of the mouse does.
    const dataTransfer = dataOf();
    await fireEvent.dragStart(row(sword), { dataTransfer });
    await fireEvent.drop(folder(/Sound/), { dataTransfer });
    await waitFor(() => expect(chosen()).toEqual(["Sound\\BTNSword.blp"]));
    expect(document.activeElement).toBe(table());
  });

  it("takes no files dragged from another window of the editor", async () => {
    await fireEvent.click(row(sword));
    vi.resetModules();
    const other = await import("./dropped.ts");
    const dataTransfer = dataOf();
    const drag = new Event("dragstart") as DragEvent;
    Object.defineProperty(drag, "dataTransfer", { value: dataTransfer });
    other.carry(drag, [fileAt("a.txt")]);
    expect(other.hasOwn(drag)).toBe(true);
    await fireEvent.dragOver(folder(/Sound/), { dataTransfer });
    await fireEvent.drop(folder(/Sound/), { dataTransfer });
    await wait(80);
    expect(imports.asked("imports.move")).toEqual([]);
  });

  it("leaves another one open that is clicked while it gets its name", async () => {
    await fireEvent.click(folder(/war3mapImported/));
    await fireEvent.contextMenu(folder(/war3mapImported/));
    await fireEvent.click(await screen.findByRole("menuitem", { name: "Rename" }));
    const box = await screen.findByLabelText("New name of war3mapImported");
    await fireEvent.input(box, { target: { value: "Icons" } });
    await fireEvent.keyDown(box, { key: "Enter" });
    await fireEvent.click(folder(/Sound/));
    await wait(80);
    folder(/Icons/);
    expect(names()).toEqual([hello]);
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

  it("is no place to go back to once no file is in it", async () => {
    for (const name of [/war3mapImported/, /Notes/, /All files/])
      await fireEvent.click(folder(name));
    const there = () => visited.map((place) => place.there?.() ?? true);
    expect(there()).toEqual([true, true, true]);
    imports.rename("war3mapImported\\Notes", "war3mapImported\\Texts");
    await waitFor(() => expect(there()).toEqual([true, false, true]));
    imports.rename("war3mapImported\\Texts", "war3mapImported\\Notes");
    await waitFor(() => expect(there()).toEqual([true, true, true]));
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
