// @vitest-environment jsdom
import { cleanup, fireEvent, screen, waitFor, within } from "@testing-library/svelte";
import { flushSync } from "svelte";
import { afterEach, describe, expect, it, vi } from "vitest";
import { FakeAudio, showSounds, soundOf } from "./testing.ts";

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

const horn = soundOf(1, "Horn", { volume: 64, pitch: 1.5, looping: true, is3D: true });
const bell = soundOf(2, "Bell", { volume: 100, imported: true, path: "war3mapImported/tone.wav" });
const war = soundOf(3, "War", { music: true, path: "Sound/Music/War.ogg" });

const contents = () => screen.getByRole("listbox", { name: "The map's sounds" });
const sound = (name: string) => screen.findByRole("option", { name });
const files = () => screen.getByRole("tree", { name: "Sound files" });
const fileRow = (name: string | RegExp) => screen.findByRole("treeitem", { name });
const values = () => within(screen.getByRole("complementary", { name: "Values of the sound" }));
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
    const buttons = within(screen.getByRole("group", { name: "Files into the map" })).getAllByRole(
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
    await fireEvent.click(await fileRow(/GruntYes1/));
    await fireEvent.click(screen.getByRole("button", { name: "Replace" }));
    await waitFor(() => values().getByText(/Takes the place of the game's file/));

    // The map can have it under another name than the sound says.
    await fireEvent.click(await sound("Bell"));
    await command("replaceFile").run();
    expect(replaced).toEqual(["Units/Orc/GruntYes1.ogg", "war3mapImported\\tone.wav"]);
  });

  it("are found by what the game plays them by", async () => {
    showSounds([]);
    await fileRow(/Hint/);
    const filter = screen.getByRole("textbox", { name: "Filter the files" });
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
  const filter = screen.getByRole("textbox", { name: "Filter the map's sounds" });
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
