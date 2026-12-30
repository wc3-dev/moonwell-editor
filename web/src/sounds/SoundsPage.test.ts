// @vitest-environment jsdom
import { cleanup, fireEvent, screen, waitFor, within } from "@testing-library/svelte";
import { flushSync } from "svelte";
import { afterEach, describe, expect, it, vi } from "vitest";
import { part } from "../bridge/index.ts";
import { settings } from "../settings/index.ts";
import { FakeAudio, showSounds, soundOf } from "./testing.ts";

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

const horn = soundOf(1, "Horn", { volume: 64, pitch: 1.5, looping: true, is3D: true });
const bell = soundOf(2, "Bell", { volume: 100, imported: true, path: "war3mapImported/tone.wav" });
const war = soundOf(3, "War", { music: true, path: "Sound/Music/War.ogg" });

const contents = () => screen.getByRole("listbox", { name: "Map sounds" });
const sound = (name: string) => screen.findByRole("option", { name });
const files = () => screen.getByRole("tree", { name: "Sound files" });
const fileRow = (name: string | RegExp) => screen.findByRole("treeitem", { name });
const values = () => within(screen.getByRole("complementary", { name: "Sound values" }));
const number = (name: string) => values().getByRole<HTMLInputElement>("textbox", { name });
const chosen = (list: HTMLElement) =>
  [...list.querySelectorAll('[aria-selected="true"]')].map((row) => row.textContent?.trim());

async function type(box: HTMLInputElement, text: string): Promise<void> {
  await fireEvent.input(box, { target: { value: text } });
  await fireEvent.keyDown(box, { key: "Enter" });
}

describe("the map's sounds", () => {
  it("stand by their names, and its music under them", async () => {
    showSounds([horn, war, bell]);
    await sound("Horn");
    const rows = [...contents().querySelectorAll("[role=option], [role=presentation]")];
    expect(rows.map(({ textContent }) => textContent?.replace(/\s+/g, " ").trim())).toEqual([
      "Sounds 2",
      "Bell",
      "Horn",
      "Music 1",
      "War",
    ]);
  });

  it("have their file shown on the stage once they are chosen, and their values beside it", async () => {
    const { visited } = showSounds([horn, bell]);
    await fireEvent.click(await sound("Horn"));
    await fileRow(/Horn\.flac/);
    expect(number("Volume").value).toBe("64");
    expect(number("Cutoff").value).toBe("3000");
    await waitFor(() => values().getByText("1:04.830"));
    await fireEvent.click(await sound("Bell"));
    await fileRow("tone.wav");
    expect(values().queryByRole("textbox", { name: "Cutoff" })).toBeNull();
    expect(visited.map(({ key, name }) => [key, name()])).toEqual([
      ["sounds:1", "Horn"],
      ["sounds:2", "Bell"],
    ]);
  });

  it("and the files go to the first and the last with Home and End", async () => {
    showSounds([horn, war, bell]);
    await sound("Horn");
    await fireEvent.keyDown(contents(), { key: "End" });
    expect(chosen(contents())).toEqual(["War"]);
    await fireEvent.keyDown(contents(), { key: "Home" });
    expect(chosen(contents())).toEqual(["Bell"]);

    await fileRow("tone.wav");
    const marked = () =>
      within(files())
        .getAllByRole("treeitem")
        .map((row) => row.className.includes("outline-line"));
    await fireEvent.keyDown(files(), { key: "End" });
    expect(marked().lastIndexOf(true)).toBe(marked().length - 1);
    await fireEvent.keyDown(files(), { key: "Home" });
    expect(marked().indexOf(true)).toBe(0);
  });

  it("are made with buttons that have a name also where there is no room for it", () => {
    showSounds([horn]);
    const buttons = within(screen.getByRole("group", { name: "File actions" })).getAllByRole(
      "button",
    );
    expect(buttons.map((button) => button.ariaLabel)).toEqual(
      buttons.map((button) => button.textContent?.trim()),
    );
  });

  it("have their file shown when the map writes its path in another way", async () => {
    showSounds([{ ...bell, path: "War3mapImported\\Tone.wav" }]);
    await fireEvent.click(await sound("Bell"));
    const row = await fileRow("tone.wav");
    await waitFor(() => expect(row.className).toContain("outline-line"));
  });

  it("show what several of them share, and take a value all at once", async () => {
    const { asked } = showSounds([horn, bell]);
    await fireEvent.click(await sound("Bell"));
    await fireEvent.click(await sound("Horn"), { ctrlKey: true });
    expect(chosen(contents())).toEqual(["Bell", "Horn"]);
    expect([number("Volume").value, number("Fade in rate").value]).toEqual(["", "10"]);
    await type(number("Volume"), "300");
    await waitFor(() => expect(number("Volume").value).toBe("127"));
    expect(asked("set")).toEqual([{ numbers: [2, 1], volume: 127 }]);
  });

  it("have a value set when one that was chosen with them was deleted", async () => {
    const { asked, command } = showSounds([horn, bell]);
    await fireEvent.click(await sound("Bell"));
    await command("deleteObject").run();
    await waitFor(() => expect(screen.queryByRole("option", { name: "Bell" })).toBeNull());
    await fireEvent.click(await sound("Horn"), { ctrlKey: true });
    await type(number("Volume"), "50");
    await waitFor(() => expect(asked("set")).toEqual([{ numbers: [1], volume: 50 }]));
  });

  it("have a value set when an undo took one of them away", async () => {
    const { asked } = showSounds([horn, bell]);
    await fireEvent.click(await sound("Horn"));
    await fireEvent.click(await sound("Bell"), { ctrlKey: true });
    // As an undo of adding it does.
    await part("sounds").remove({ numbers: [2] });
    await waitFor(() => expect(screen.queryByRole("option", { name: "Bell" })).toBeNull());
    await type(number("Volume"), "50");
    await waitFor(() => expect(asked("set")).toEqual([{ numbers: [1], volume: 50 }]));
  });

  it("have the keys go to their list after a right click on one that is chosen", async () => {
    showSounds([horn]);
    const row = await sound("Horn");
    await fireEvent.click(row);
    // The press of a mouse button gives the row the focus in a browser.
    row.focus();
    await fireEvent.contextMenu(row);
    await fireEvent.keyDown(await screen.findByRole("menu"), { key: "Escape" });
    await waitFor(() => expect(screen.queryByRole("menu")).toBeNull());
    await waitFor(() => expect(document.activeElement).toBe(contents()));
  });

  it("stay where they are scrolled to when a value is set, until one gets another name", async () => {
    const many = Array.from({ length: 80 }, (_, at) => soundOf(at + 1, `Yes${at + 1}`));
    const { asked, command } = showSounds(many);
    await fireEvent.click(await sound("Yes1"));
    contents().scrollTop = 1200;
    await type(number("Volume"), "50");
    // The page reads the sounds again after the edit.
    await waitFor(() => expect(asked("list").length).toBe(2));
    await new Promise((done) => setTimeout(done, 50));
    expect(contents().scrollTop).toBe(1200);

    await command("rename").run();
    flushSync();
    expect(contents().scrollTop).toBeLessThan(50);
  });

  it("are chosen from the first to the last that are clicked with Shift", async () => {
    const { command } = showSounds([horn, bell, soundOf(4, "Drum")]);
    await fireEvent.click(await sound("Bell"), { shiftKey: true });
    await fireEvent.click(await sound("Horn"), { shiftKey: true });
    expect(chosen(contents())).toEqual(["Bell", "Drum", "Horn"]);

    // Also from where the one clicked last is gone.
    await fireEvent.click(await sound("Bell"));
    await command("deleteObject").run();
    await waitFor(() => expect(screen.queryByRole("option", { name: "Bell" })).toBeNull());
    await fireEvent.click(await sound("Drum"), { shiftKey: true });
    await fireEvent.click(await sound("Horn"), { shiftKey: true });
    expect(chosen(contents())).toEqual(["Drum", "Horn"]);
  });

  it("have their file shown on a stage that was filtered, and leave the filter when it finds that", async () => {
    showSounds([horn, bell]);
    await fileRow(/Hint/);
    const filter = screen.getByRole<HTMLInputElement>("textbox", { name: "Filter files" });
    await fireEvent.input(filter, { target: { value: "gruntyes" } });
    await waitFor(() => expect(screen.queryByRole("treeitem", { name: /Hint/ })).toBeNull());
    await fireEvent.click(await sound("Bell"));
    await fileRow("tone.wav");
    await fireEvent.input(filter, { target: { value: "horn" } });
    await fireEvent.click(await sound("Horn"));
    await fileRow(/Horn\.flac/);
    expect(filter.value).toBe("horn");
  });

  it("are places to go back to for as long as the map has them", async () => {
    const { visited, command } = showSounds([horn, bell]);
    await fireEvent.click(await sound("Bell"));
    await command("deleteObject").run();
    await waitFor(() => expect(screen.queryByRole("option", { name: "Bell" })).toBeNull());
    await fireEvent.click(await sound("Horn"));
    expect(visited.map(({ name }) => name())).toEqual(["Bell", "Horn"]);
    expect(visited.map(({ there }) => there?.())).toEqual([false, true]);
  });

  it("are gone to from another page, also when the filter does not find them", async () => {
    const { showSound, visited } = showSounds([horn, bell]);
    const filter = screen.getByRole("textbox", { name: "Filter sounds" });
    await fireEvent.input(filter, { target: { value: "horn" } });
    await showSound(2);
    await sound("Bell");
    expect(chosen(contents())).toEqual(["Bell"]);
    expect(visited.map(({ name }) => name())).toEqual(["Bell"]);
    await showSound(9);
    expect(chosen(contents())).toEqual(["Bell"]);
  });

  it("are renamed when only one shows as chosen, or is there still, of those that were chosen", async () => {
    const { command } = showSounds([horn, bell]);
    const chooseBoth = async () => {
      await fireEvent.click(await sound("Bell"));
      await fireEvent.click(await sound("Horn"), { ctrlKey: true });
    };
    const filter = (value: string) =>
      fireEvent.input(screen.getByRole("textbox", { name: "Filter sounds" }), {
        target: { value },
      });
    await chooseBoth();
    expect(command("rename").ready?.()).toBe(false);
    await filter("horn");
    expect(command("rename").ready?.()).toBe(true);
    await fireEvent.contextMenu(await sound("Horn"));
    await fireEvent.click(await screen.findByRole("menuitem", { name: /Rename/ }));
    const box = await within(contents()).findByRole<HTMLInputElement>("textbox", { name: "Name" });
    expect(box.value).toBe("Horn");
    await fireEvent.keyDown(box, { key: "Escape" });
    await filter("");
    await chooseBoth();
    // As an undo of adding it does.
    await part("sounds").remove({ numbers: [2] });
    await waitFor(() => expect(command("rename").ready?.()).toBe(true));
  });

  it("clear the filter when going back to a hidden sound or renaming one, and leave hidden sounds unedited and undeleted", async () => {
    const { asked, command, visited } = showSounds([horn, bell]);
    await fireEvent.click(await sound("Bell"));
    await fireEvent.click(await sound("Horn"));
    const filter = screen.getByRole<HTMLInputElement>("textbox", {
      name: "Filter sounds",
    });
    await fireEvent.input(filter, { target: { value: "horn" } });

    // Going back to Bell clears the filter and shows Bell again.
    visited[0]?.show();
    flushSync();
    expect(filter.value).toBe("");
    expect(chosen(contents())).toEqual(["Bell"]);
    expect(number("Volume")).toBeDefined();

    // When the filter hides the chosen sound, delete is off and rename still works.
    await fireEvent.input(filter, { target: { value: "horn" } });
    flushSync();
    expect(command("deleteObject").ready?.()).toBe(false);
    await command("deleteObject").run();
    expect(asked("remove")).toEqual([]);
    expect(command("rename").ready?.()).toBe(true);
    await command("rename").run();
    flushSync();
    expect(filter.value).toBe("");
    expect(within(contents()).getByRole("textbox", { name: "Name" })).toBeDefined();
  });

  it("sends typed values before clearing the filter when going back to a hidden sound", async () => {
    const { asked, visited } = showSounds([horn, bell]);
    await fireEvent.click(await sound("Bell"));
    await fireEvent.click(await sound("Horn"), { ctrlKey: true });
    const filter = screen.getByRole<HTMLInputElement>("textbox", {
      name: "Filter sounds",
    });
    await fireEvent.input(filter, { target: { value: "horn" } });
    flushSync();

    // Type Volume without pressing Enter, then go back to Bell.
    await fireEvent.input(number("Volume"), { target: { value: "50" } });
    visited[0]?.show();
    flushSync();
    await waitFor(() => expect(asked("set")).toEqual([{ numbers: [1], volume: 50 }]));
  });

  it("sends typed values before clearing the filter when opening a hidden sound from another page", async () => {
    const { asked, showSound } = showSounds([horn, bell]);
    await fireEvent.click(await sound("Bell"));
    await fireEvent.click(await sound("Horn"), { ctrlKey: true });
    const filter = screen.getByRole<HTMLInputElement>("textbox", {
      name: "Filter sounds",
    });
    await fireEvent.input(filter, { target: { value: "horn" } });
    flushSync();

    // Type Volume without pressing Enter, then open Bell from another page.
    await fireEvent.input(number("Volume"), { target: { value: "40" } });
    await showSound(2);
    await waitFor(() => expect(asked("set")).toEqual([{ numbers: [1], volume: 40 }]));
  });

  it("stay chosen when the filter does not find their new name, until something else is chosen", async () => {
    const hornets = soundOf(3, "Hornets");
    const { command } = showSounds([soundOf(1, "Horn", { path: "Sound/a.flac" }), hornets]);
    const filter = screen.getByRole("textbox", { name: "Filter sounds" });
    await fireEvent.input(filter, { target: { value: "horn" } });
    await fireEvent.click(await sound("Horn"));
    const name = number("Name");
    name.focus();
    await type(name, "Trumpet");
    await sound("Trumpet");
    expect(chosen(contents())).toEqual(["Trumpet"]);
    expect(number("Volume").value).toBe("127");
    expect(document.activeElement).toBe(number("Name"));

    await command("rename").run();
    await type(await within(contents()).findByRole("textbox", { name: "Name" }), "Tuba");
    await sound("Tuba");
    expect(chosen(contents())).toEqual(["Tuba"]);

    await fireEvent.click(await sound("Hornets"));
    expect(screen.queryByRole("option", { name: "Tuba" })).toBeNull();
  });

  it("have only a name and a file when they are music", async () => {
    showSounds([war]);
    await fireEvent.click(await sound("War"));
    expect(number("Name").value).toBe("War");
    expect(values().queryByRole("textbox", { name: "Volume" })).toBeNull();
  });

  it("get another name in the list, and say why one is refused", async () => {
    const { asked, command, said } = showSounds([horn, bell]);
    await fireEvent.click(await sound("Horn"));
    await command("rename").run();
    const box = await within(contents()).findByRole<HTMLInputElement>("textbox", { name: "Name" });
    await type(box, "Trumpet");
    await sound("Trumpet");
    expect(asked("rename")).toEqual([{ number: 1, name: "Trumpet" }]);
    await type(number("Name"), "Bell");
    await waitFor(() => expect(said).toEqual(["Taken."]));
  });
});

describe("deleting", () => {
  it("asks first when a trigger uses it, and names those that would miss a value", async () => {
    const uses = {
      gg_snd_Horn: { users: [{ id: 7, name: "Attack", inText: false }], emptied: ["Attack"] },
    };
    const { asked, command, shownTriggers } = showSounds([horn, bell], uses);
    await fireEvent.click(await sound("Horn"));
    await fireEvent.click(await values().findByRole("button", { name: "Attack" }));
    expect(shownTriggers).toEqual([7]);

    await command("deleteObject").run();
    const dialog = within(await screen.findByRole("dialog"));
    dialog.getByText("Horn is used by Attack. Delete it?");
    dialog.getByText("1 trigger uses it, and would have a value missing:");
    expect(asked("remove")).toEqual([]);
    await fireEvent.click(dialog.getByRole("button", { name: "Delete" }));
    await waitFor(() => expect(screen.queryByRole("option", { name: "Horn" })).toBeNull());
    expect(asked("remove")).toEqual([{ numbers: [1] }]);
  });

  it("asks nothing when the settings have it ask nothing", async () => {
    settings.confirm = false;
    try {
      const users = [{ id: 1, name: "Melee Initialization", inText: false }];
      const { asked, command } = showSounds([horn], { gg_snd_Horn: { users, emptied: [] } });
      await fireEvent.click(await sound("Horn"));
      await command("deleteObject").run();
      expect(screen.queryByRole("dialog")).toBeNull();
      expect(asked("remove")).toEqual([{ numbers: [1] }]);
    } finally {
      settings.confirm = true;
    }
  });

  it("leaves the sounds of a map that is opened meanwhile alone", async () => {
    const { asked, command, open } = showSounds([horn, bell]);
    await fireEvent.click(await sound("Horn"));
    const deleting = command("deleteObject").run();
    open("B");
    await deleting;
    expect(asked("remove")).toEqual([]);
  });

  it("leaves them alone when the map is read again meanwhile, which counts them anew", async () => {
    const { asked, command, open, visited } = showSounds([horn, bell]);
    await fireEvent.click(await sound("Horn"));
    expect(visited[0]?.there?.()).toBe(true);
    const deleting = command("deleteObject").run();
    open("A", true);
    flushSync();
    await deleting;
    expect(asked("remove")).toEqual([]);
    expect(chosen(contents())).toEqual([]);
    expect(visited[0]?.there?.()).toBe(false);
  });

  it("asks nothing for one that nothing uses, and says how to get it back", async () => {
    const { command, said } = showSounds([horn, bell]);
    await fireEvent.click(await sound("Bell"));
    await command("deleteObject").run();
    await waitFor(() => expect(said).toEqual(["Deleted Bell · Ctrl Z brings it back"]));
    expect(command("deleteObject").ready?.()).toBe(false);
  });
});

describe("the files", () => {
  it("are the game's sounds, its music, or the map's own", async () => {
    showSounds([]);
    await fileRow(/Hint\.flac/);
    expect(screen.queryByRole("treeitem", { name: /War/ })).toBeNull();
    await fireEvent.click(screen.getByRole("button", { name: "Music", pressed: false }));
    await fileRow(/War\.ogg/);
    await fireEvent.click(screen.getByRole("button", { name: "Imported" }));
    await fileRow("tone.wav");
  });

  it("become sounds, which are chosen then", async () => {
    const { asked, command } = showSounds([]);
    expect(command("useAsSound").ready?.()).toBe(false);
    await fireEvent.click(await fileRow(/Hint\.flac/));
    await fireEvent.click(await fileRow(/GruntYes1/), { ctrlKey: true });
    values().getByText("2 files");
    await fireEvent.click(screen.getByRole("button", { name: "Use as sound" }));
    await sound("GruntYes1");
    expect(asked("add")).toEqual([
      { paths: ["Sound/Hint.flac", "Units/Orc/GruntYes1.ogg"], music: false },
    ]);
    await waitFor(() => expect(chosen(contents())).toEqual(["GruntYes1", "Hint"]));
    expect(chosen(files())).toEqual([]);
  });

  it("are not used or replaced in a map that is opened meanwhile", async () => {
    const { command, open, replaced } = showSounds([horn]);
    await fireEvent.click(await fileRow(/Hint\.flac/));
    const using = command("useAsSound").run();
    open("B");
    await using;
    await sound("Hint");
    expect(chosen(contents())).toEqual([]);

    await fireEvent.click(await fileRow(/Hint\.flac/));
    const replacing = command("replaceFile").run();
    open("C");
    await replacing;
    expect(replaced).toEqual([]);
  });

  it("come in from the user, chosen to make sounds of", async () => {
    const page = showSounds([horn]);
    await fireEvent.click(await sound("Horn"));
    page.chosen.push("war3mapImported\\voice.mp3", "war3mapImported\\Orc\\yes.wav");
    await fireEvent.click(screen.getByRole("button", { name: "Import" }));
    await fileRow("voice.mp3");
    expect(page.brought).toEqual([[".wav", ".mp3", ".ogg", ".flac"]]);
    await waitFor(() => expect(chosen(files())).toEqual(["yes.wav", "voice.mp3"]));
    expect(chosen(contents())).toEqual([]);
    await page.command("useAsMusic").run();
    expect(page.asked("add")).toEqual([
      { paths: ["war3mapImported/voice.mp3", "war3mapImported/Orc/yes.wav"], music: true },
    ]);
  });

  it("are not chosen any more once they are gone, or have another name", async () => {
    const page = showSounds([horn]);
    page.chosen.push("war3mapImported\\voice.mp3");
    await fireEvent.click(screen.getByRole("button", { name: "Import" }));
    await waitFor(() => expect(chosen(files())).toEqual(["voice.mp3"]));
    page.unimport("war3mapImported\\voice.mp3");
    await waitFor(() => expect(screen.queryByRole("treeitem", { name: "voice.mp3" })).toBeNull());
    values().getByText("Select a sound of the map, or a file to make one of.");
    expect(page.command("useAsSound").ready?.()).toBe(false);
    expect(page.command("playSound").ready?.()).toBe(false);
    await fireEvent.click(await fileRow("tone.wav"), { ctrlKey: true });
    await page.command("useAsSound").run();
    expect(page.asked("add")).toEqual([{ paths: ["war3mapImported/tone.wav"], music: false }]);

    await fireEvent.click(await fileRow("tone.wav"));
    page.moveFile("war3mapImported\\tone.wav", "war3mapImported\\horn.wav");
    await fileRow("horn.wav");
    expect(page.command("useAsMusic").ready?.()).toBe(false);
  });

  it("have the name that the map has for them, once, whatever language they are for", async () => {
    const page = showSounds([]);
    const inFolder = (folder: string, name: string) => `${folder}.w3mod\\war3mapImported\\${name}`;
    page.chosen.push(
      inFolder("_DE", "tone.wav"),
      inFolder("_Locales\\deDE", "Hello.wav"),
      inFolder("_HD", "hello.wav"),
    );
    await fireEvent.click(screen.getByRole("button", { name: "Import" }));
    await waitFor(() => expect(chosen(files()).length).toBe(2));
    await page.command("useAsSound").run();
    expect(page.asked("add")).toEqual([
      { paths: ["war3mapImported/tone.wav", "war3mapImported/hello.wav"], music: false },
    ]);
  });

  it("are chosen from the first to the last that are clicked with Shift", async () => {
    showSounds([horn]);
    await fireEvent.click(await fileRow(/Hint\.flac/), { shiftKey: true });
    await fireEvent.click(await fileRow(/GruntYes1/), { shiftKey: true });
    expect(chosen(files()).length).toBe(3);
  });

  it("have the keys go to their tree after a right click on one that is chosen", async () => {
    showSounds([]);
    const row = await fileRow(/Hint/);
    await fireEvent.click(row);
    row.focus();
    await fireEvent.contextMenu(row);
    await fireEvent.keyDown(await screen.findByRole("menu"), { key: "Escape" });
    await waitFor(() => expect(document.activeElement).toBe(files()));
  });

  it("become sounds without taking the user from what they chose meanwhile", async () => {
    const page = showSounds([horn]);
    await fireEvent.click(await fileRow(/Hint/));
    const using = page.command("useAsSound").run();
    await fireEvent.click(await sound("Horn"));
    await using;
    await sound("Hint");
    expect(chosen(contents())).toEqual(["Horn"]);

    page.chosen.push("war3mapImported\\voice.mp3");
    const importing = page.command("importFiles").run();
    await fireEvent.click(await sound("Hint"));
    await importing;
    expect(chosen(contents())).toEqual(["Hint"]);
    expect(chosen(files())).toEqual([]);
  });

  it("leave the keys of back and forward to the window", async () => {
    showSounds([]);
    await fileRow(/Hint\.flac/);
    // True when nothing took the key.
    expect(await fireEvent.keyDown(files(), { key: "ArrowLeft", altKey: true })).toBe(true);
    expect(await fireEvent.keyDown(files(), { key: "ArrowLeft" })).toBe(false);
  });

  it("stay as they were when the user brings none in", async () => {
    const { command } = showSounds([]);
    await fireEvent.click(await fileRow(/Hint\.flac/));
    await command("importFiles").run();
    expect(chosen(files())).toEqual(["Hint.flac"]);
  });

  it("are replaced where they are, one at a time, the game's for this map", async () => {
    const { command, replaced } = showSounds([bell]);
    expect(command("replaceFile").ready?.()).toBe(false);
    await fireEvent.click(await fileRow(/Hint\.flac/));
    await fireEvent.click(await fileRow(/GruntYes1/), { ctrlKey: true });
    expect(command("replaceFile").ready?.()).toBe(false);
    expect(values().queryByRole("button", { name: "Replace" })).toBeNull();
    await fireEvent.click(await fileRow(/GruntYes1/));
    await fireEvent.click(values().getByRole("button", { name: "Replace" }));
    await waitFor(() => values().getByText(/Takes the place of the game's file/));

    // The map can have it under another name than the sound says.
    await fireEvent.click(await sound("Bell"));
    await command("replaceFile").run();
    expect(replaced).toEqual(["Units/Orc/GruntYes1.ogg", "war3mapImported\\tone.wav"]);
  });

  it("are found by what the game plays them by", async () => {
    showSounds([]);
    await fileRow(/Hint/);
    const filter = screen.getByRole("textbox", { name: "Filter files" });
    await fireEvent.input(filter, { target: { value: "gruntyes" } });
    await waitFor(() => expect(screen.queryByRole("treeitem", { name: /Hint/ })).toBeNull());
    await fileRow(/GruntYes1/);
    await fireEvent.keyDown(filter, { key: "Escape" });
    await fileRow(/Hint/);
  });
});

it("the contents have the cursor in their filter once the user asks for that", async () => {
  const { command } = showSounds([]);
  command("filterContents").run();
  const filter = screen.getByRole("textbox", { name: "Filter sounds" });
  await waitFor(() => expect(document.activeElement).toBe(filter));
});

describe("playing", () => {
  it("has the sound's own volume, pitch and looping, also as they change", async () => {
    const { command } = showSounds([horn]);
    await fireEvent.click(await sound("Horn"));
    await command("playSound").run();
    const audio = FakeAudio.last;
    expect(audio).toMatchObject({ playing: true, playbackRate: 1.5, loop: true });
    expect(audio.preservesPitch).toBe(false);
    expect(audio.volume).toBeCloseTo(64 / 127);
    values().getByRole("button", { name: "Stop" });

    await type(number("Pitch"), "0.5");
    await waitFor(() => expect(audio.playbackRate).toBe(0.5));
    await command("playSound").run();
    expect(audio.playing).toBe(false);
    await values().findByRole("button", { name: "Play" });
  });

  it("goes by a value that was set while its file was on the way", async () => {
    const { command, core } = showSounds([horn]);
    let arrive = () => {};
    const file = new Promise<void>((done) => {
      arrive = done;
    });
    vi.mocked(core.read).mockImplementation(async (_, use) => {
      await file;
      return use(new Uint8Array([1]));
    });
    await fireEvent.click(await sound("Horn"));
    const starts = command("playSound").run();
    await type(number("Volume"), "127");
    await waitFor(() => expect(number("Volume").value).toBe("127"));
    await new Promise((done) => setTimeout(done, 50));
    arrive();
    await starts;
    expect(FakeAudio.last.volume).toBe(1);
  });

  it("starts the bar of the next sound at none", async () => {
    const { command } = showSounds([horn, bell]);
    await fireEvent.click(await sound("Horn"));
    await command("playSound").run();
    const first = FakeAudio.last;
    first.currentTime = 3;
    first.ontimeupdate?.();
    await fireEvent.click(await sound("Bell"));
    await command("playSound").run();
    // The browser tells once more where one is that was paused.
    first.ontimeupdate?.();
    await waitFor(() => values().getByRole("button", { name: "Stop" }));
    expect(document.querySelector<HTMLElement>("span.bg-accent")?.style.width).toBe("0%");
  });

  it("stops with a sound that an undo takes away, and when the map is read again", async () => {
    const { command, open } = showSounds([horn, bell]);
    await fireEvent.click(await sound("Horn"));
    await command("playSound").run();
    // As an undo of adding it does.
    await part("sounds").remove({ numbers: [1] });
    await waitFor(() => expect(screen.queryByRole("option", { name: "Horn" })).toBeNull());
    await waitFor(() => expect(FakeAudio.last.playing).toBe(false));

    await fireEvent.click(await sound("Bell"));
    await command("playSound").run();
    expect(FakeAudio.last.playing).toBe(true);
    open("A", true);
    await waitFor(() => expect(FakeAudio.last.playing).toBe(false));
  });

  it("is of one at a time, and of a file as it is", async () => {
    const { command } = showSounds([horn]);
    await fireEvent.click(await sound("Horn"));
    await command("playSound").run();
    const first = FakeAudio.last;
    await fireEvent.dblClick(await fileRow(/Hint/));
    // A double click has two clicks before it.
    await fireEvent.click(await fileRow(/Hint/));
    await command("playSound").run();
    await waitFor(() => expect(FakeAudio.last).not.toBe(first));
    expect(first.playing).toBe(false);
    expect(FakeAudio.last).toMatchObject({
      playing: true,
      volume: 1,
      playbackRate: 1,
      loop: false,
    });
  });

  it("does not start once it was stopped, or the map is another, while its file is found", async () => {
    const { command, open } = showSounds([horn]);
    const { last } = FakeAudio;
    await fireEvent.click(await sound("Horn"));
    let playing = command("playSound").run();
    await fireEvent.keyDown(contents(), { key: "Escape" });
    await playing;
    expect(chosen(contents())).toEqual(["Horn"]);
    playing = command("playSound").run();
    open("B");
    await playing;
    expect(FakeAudio.last).toBe(last);
  });

  it("stops with Esc, which then lets go of what is chosen, and with the map", async () => {
    const { command, open } = showSounds([horn]);
    await fireEvent.click(await sound("Horn"));
    await command("playSound").run();
    await fireEvent.keyDown(contents(), { key: "Escape" });
    expect(FakeAudio.last.playing).toBe(false);
    expect(chosen(contents())).toEqual(["Horn"]);
    await fireEvent.keyDown(contents(), { key: "Escape" });
    expect(chosen(contents())).toEqual([]);

    await fireEvent.click(await sound("Horn"));
    await command("playSound").run();
    expect(FakeAudio.last.playing).toBe(true);
    open("B");
    await waitFor(() => expect(FakeAudio.last.playing).toBe(false));
  });
});
