// @vitest-environment jsdom
import { cleanup, fireEvent, screen, waitFor, within } from "@testing-library/svelte";
import { flushSync } from "svelte";
import { afterEach, describe, expect, it, vi } from "vitest";
import type { CompositeMapArgs } from "../../bridge/index.ts";
import { answered, mapAt, refused } from "../../bridge/testing.ts";
import { type Answers, aSubject, press, showWindow, stateOf } from "../testing.ts";
import { aMap } from "./testing.ts";

afterEach(cleanup);

const maps = {
  "C:\\Maps\\Summer.w3x": aMap("Summer.w3x", 64, 64),
  "C:\\Maps\\Snow.w3x": aMap("Snow.w3x", 64, 64, {
    title: "Snow Fields",
    tileset: "N",
    tilesetName: "Northrend",
  }),
};
const made = "C:\\Maps\\Composite.w3x";
const [summer, snow] = Object.keys(maps) as [string, string];

/** The window with the dialog open. */
async function ask(own: Answers = {}) {
  const all = await showWindow({
    "newMap.askPieces": () => answered([summer, snow]),
    "newMap.piece": ({ path }: { path: keyof typeof maps }) =>
      maps[path] ? answered(maps[path]) : refused("mapFile", `${path} is no map.`),
    "newMap.composite": () => answered({ path: made, notes: [] }),
    ...own,
  });
  all.shell.command("compositeMap").run();
  flushSync();
  const dialog = within(await screen.findByRole("dialog", { name: "Create composite map" }));
  const button = (name: string) => dialog.getByRole<HTMLButtonElement>("button", { name });
  const click = (name: string, role = "button") =>
    fireEvent.click(dialog.getByRole(role, { name }));
  const composites = () => all.asked("newMap.composite") as CompositeMapArgs[];
  /** Adds both maps. */
  async function add(): Promise<void> {
    await click("Add Maps…");
    await dialog.findByRole("button", { name: "Snow.w3x" });
    await waitFor(() => expect(button("Create").disabled).toBe(false));
  }
  return { ...all, dialog, button, click, composites, add };
}

/** The question whether the maps' files come along. */
const question = async () => within(await screen.findByRole("dialog", { name: "Imported files" }));

const isGone = () => waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());

describe("a composite map", () => {
  it("lays them side by side, and opens the map that they make", async () => {
    const { add, asked, button, click, dialog, composites } = await ask();
    expect(button("Create").disabled).toBe(true);
    await add();
    dialog.getByText(/Size: 128 × 64/);
    await click("Create");
    await isGone();
    const { playable: part } = maps[summer as keyof typeof maps];
    const plain = { part, bottom: 0, turns: 0, mirrored: false, levels: 0, imports: true };
    expect(composites()).toEqual([
      {
        pieces: [
          { ...plain, path: summer, left: 0 },
          { ...plain, path: snow, left: 52 },
        ],
        tileset: "L",
        doodads: true,
        blend: 4,
        lua: false,
        path: null,
      },
    ]);
    expect(asked("map.open")).toEqual([{ path: made, discard: false }]);
  });

  it("does with the chosen one what the buttons say", async () => {
    const { add, button, click, dialog, composites } = await ask();
    await add();
    await click("Turn left");
    await click("Mirror left and right");
    await click("Whole map", "radio");
    expect(button("Move in front").disabled).toBe(true);
    await click("Move behind");
    await click("Doodads and destructibles", "checkbox");
    await click("Lua", "radio");
    const levels = dialog.getByRole("textbox", { name: "Cliff levels" });
    await fireEvent.input(levels, { target: { value: "2" } });
    await fireEvent.keyDown(levels, { key: "Enter" });
    await click("Create");
    await isGone();
    const [args] = composites();
    expect(args).toMatchObject({ doodads: false, lua: true });
    expect(args?.pieces.map(({ path }) => path)).toEqual([snow, summer]);
    expect(args?.pieces[0]).toMatchObject({
      part: { left: 0, bottom: 0, right: 64, top: 64 },
      turns: 3,
      mirrored: true,
      levels: 2,
    });
  });

  it("moves a map with the mouse and the arrows, and crops it by its edges", async () => {
    const { add, shell } = await ask();
    await add();
    const { composite } = shell;
    const at = () => composite.pieces.map(({ left, bottom }) => [left, bottom]);
    const box = document.querySelector('[data-piece="1"]') as HTMLElement;
    const scale = Number.parseFloat(box.style.width) / 52;
    await fireEvent.pointerDown(box, { button: 0, clientX: 100, clientY: 100 });
    await fireEvent.pointerMove(box, { clientX: 100, clientY: 100 - 20 * scale });
    await fireEvent.pointerUp(box);
    expect(at()).toEqual([
      [0, 20],
      [52, 0],
    ]);
    await fireEvent.keyDown(box, { key: "ArrowLeft" });
    await fireEvent.keyDown(box, { key: "ArrowDown", shiftKey: true });
    expect(at()[0]).toEqual([-1, 12]);

    const edge = document.querySelector('[data-grip="-1 0"]') as HTMLElement;
    const now = Number.parseFloat(box.style.width) / 52;
    await fireEvent.pointerDown(edge, { button: 0, clientX: 0, clientY: 0 });
    await fireEvent.pointerMove(edge, { clientX: 10 * now, clientY: 0 });
    await fireEvent.pointerUp(edge);
    expect(composite.pieces[0]?.part).toEqual({ left: 16, bottom: 4, right: 58, top: 56 });

    await fireEvent.keyDown(box, { key: "Delete" });
    expect(composite.pieces.map(({ map }) => map.path)).toEqual([snow]);
  });

  it("says what could not be read, and keeps the others", async () => {
    const { click, dialog, shell } = await ask({
      "newMap.askPieces": () => answered(["C:\\No.w3x", summer]),
    });
    await click("Add Maps…");
    expect((await dialog.findByRole("alert")).textContent).toBe("C:\\No.w3x is no map.");
    await waitFor(() =>
      expect(shell.composite.pieces.map(({ map }) => map.path)).toEqual([summer]),
    );
  });

  it("says what is not in the new map as it was", async () => {
    const { add, asked, click } = await ask({
      "newMap.composite": () => answered({ path: made, notes: ["Two trees were left out."] }),
    });
    await add();
    await click("Create");
    const done = within(await screen.findByRole("dialog", { name: "Composite map created" }));
    done.getByText("Two trees were left out.");
    expect(asked("map.open")).toHaveLength(1);
    await press("Escape");
    await isGone();
  });

  it("is as it was left when the dialog was closed", async () => {
    const { add, click, shell } = await ask();
    await add();
    await click("Turn right");
    await click("Cancel");
    await isGone();
    shell.command("compositeMap").run();
    await screen.findByRole("dialog", { name: "Create composite map" });
    expect(shell.composite.pieces.map(({ turns }) => turns)).toEqual([0, 3]);
  });

  it("is begun in the dialog of a new map", async () => {
    const { shell } = await showWindow();
    expect(shell.menuOf("file").map((item) => (item === "line" ? item : item.name))).not.toContain(
      "Join Terrain to This Map…",
    );
    shell.command("newMap").run();
    flushSync();
    const dialog = within(await screen.findByRole("dialog", { name: "New map" }));
    await fireEvent.click(dialog.getByRole("button", { name: "Create Composite Map…" }));
    await screen.findByRole("dialog", { name: "Create composite map" });
  });

  it("asks once whether the files that new maps import come along", async () => {
    const files = { imports: 12, importsSize: 20_480 };
    const { click, dialog, composites, shell, button } = await ask({
      "newMap.piece": ({ path }: { path: keyof typeof maps }) =>
        answered({ ...maps[path], ...(path === snow ? files : {}) }),
    });
    await click("Add Maps…");
    const asked = await question();
    expect(asked.getAllByRole("listitem").map((item) => item.textContent)).toEqual([
      "Snow.w3x 12 files, 20 KB",
    ]);
    await fireEvent.click(asked.getByRole("button", { name: "Leave Out" }));
    await waitFor(() => expect(screen.queryByText(/use imported files/)).toBeNull());
    const box = () => dialog.queryByRole<HTMLInputElement>("checkbox", { name: "Imported files" });
    expect(box()?.checked).toBe(false);

    // Another piece of the same map does as the first, and both can be changed.
    await click("Add Maps…");
    await waitFor(() => expect(shell.composite.pieces).toHaveLength(4));
    await waitFor(() => expect(button("Create").disabled).toBe(false));
    expect(screen.queryByText(/use imported files/)).toBeNull();
    const ofSnow = () =>
      shell.composite.pieces.filter(({ map }) => map.path === snow).map(({ imports }) => imports);
    expect(ofSnow()).toEqual([false, false]);
    await click("Imported files", "checkbox");
    expect(ofSnow()).toEqual([true, true]);
    await click("Create");
    await isGone();
    expect(composites()[0]?.pieces.map(({ imports }) => imports)).toEqual([true, true, true, true]);
  });

  it("does not make a map that is too large", async () => {
    const { add, button, dialog, shell } = await ask();
    await add();
    const [first] = shell.composite.pieces;
    if (first) shell.composite.set({ ...first, left: 900 });
    await dialog.findByText("Too large: at most 468 × 468 can be played on.");
    expect(button("Create").disabled).toBe(true);
  });

  it("takes the open map, and paths where the core has no dialogs of the system's", async () => {
    const { answers, asked, click, dialog, composites, button } = await ask({
      "map.current": () => answered({ map: { ...mapAt(summer) }, state: stateOf(1) }),
      "newMap.askPieces": () => refused("noDialogs"),
      "newMap.composite": () => refused("noDialogs"),
    });
    await click("Add Open Map");
    await dialog.findAllByRole("button", { name: "Summer.w3x", pressed: true });
    await waitFor(() => expect(dialog.queryByRole("button", { name: "Add Open Map" })).toBeNull());
    await click("Add Maps…");
    const source = await dialog.findByRole("textbox", { name: "Full path of a map" });
    await fireEvent.input(source, { target: { value: ` ${snow} ` } });
    await fireEvent.keyDown(source, { key: "Enter" });
    await dialog.findByRole("button", { name: "Snow.w3x" });
    expect(asked("newMap.piece")).toEqual([{ path: summer }, { path: snow }]);

    await waitFor(() => expect(button("Create").disabled).toBe(false));
    await click("Create");
    const path = await dialog.findByRole("textbox", { name: "Full path, with or without .w3x" });
    await fireEvent.input(path, { target: { value: "D:\\New" } });
    answers["newMap.composite"] = () => answered({ path: "D:\\New.w3x", notes: [] });
    await click("Create");
    await isGone();
    expect(composites().at(-1)?.path).toBe("D:\\New");
  });
});

describe("a composite map of the open one", () => {
  const open = "C:\\Maps\\Mine.w3x";
  const mine = aMap("Mine.w3x", 96, 96, {
    playable: { left: 10, bottom: 10, right: 86, top: 86 },
  });

  /** The window with a map open whose ground something has, and the dialog over it. */
  async function askOpen(make: () => Promise<string[]> = async () => []) {
    const compositeMaker = { look: vi.fn(async () => mine), make: vi.fn(make) };
    const ground = { ...aSubject("showTerrain", "Terrain Editor"), compositeMaker };
    const all = await showWindow(
      {
        "map.current": () => answered({ map: mapAt(open), state: stateOf(1) }),
        "newMap.askPieces": () => answered([summer]),
        "newMap.piece": ({ path }: { path: keyof typeof maps }) => answered(maps[path]),
      },
      undefined,
      [ground],
    );
    const item = all.shell.menuOf("tools").find((each) => each !== "line");
    expect(item).toMatchObject({ name: "Join Terrain to This Map…", off: false });
    item?.run();
    flushSync();
    const dialog = within(await screen.findByRole("dialog", { name: "Create composite map" }));
    const click = (name: string) => fireEvent.click(dialog.getByRole("button", { name }));
    await dialog.findByRole("button", { name: "Mine.w3x open" });
    return { ...all, dialog, click, compositeMaker };
  }

  it("lays them over it, and it can only go to another place", async () => {
    const { click, dialog, compositeMaker, shell } = await askOpen();
    const button = (name: string) => dialog.getByRole<HTMLButtonElement>("button", { name });
    expect(dialog.queryByText("Script")).toBeNull();
    expect(button("Join").disabled).toBe(true);
    // All that it has stays, so it keeps its size.
    dialog.getByText(/Size: 96 × 96/);
    await click("Mine.w3x open");
    for (const name of ["Turn left", "Duplicate", "Remove", "Move in front"])
      expect(button(name).disabled).toBe(true);
    expect(document.querySelector("[data-grip]")).toBeNull();
    const box = document.querySelector('[data-piece="0"]') as HTMLElement;
    await fireEvent.keyDown(box, { key: "Delete" });
    await fireEvent.keyDown(box, { key: "ArrowLeft" });

    await click("Add Maps…");
    await waitFor(() => expect(button("Join").disabled).toBe(false));
    expect(button("Move behind").disabled).toBe(true);
    dialog.getByText(/Size: 160 × 96/);
    await click("Join");
    await isGone();
    const part = maps[summer as keyof typeof maps]?.playable;
    expect(compositeMaker.make.mock.calls).toEqual([
      [
        {
          pieces: [
            {
              ...{ path: summer, part, left: 75, bottom: 0 },
              ...{ turns: 0, mirrored: false, levels: 0, imports: true },
            },
          ],
          ...{ left: -1, bottom: 0, doodads: true, blend: 4 },
        },
      ],
    ]);
    expect(shell.notice?.text).toBe("Composite map created");
    expect(shell.openComposite.pieces).toEqual([]);
  });

  it("says what is not as it was, and what was refused", async () => {
    const answers = [async () => Promise.reject(new Error("No room.")), async () => ["One tree."]];
    const { click, dialog, shell } = await askOpen(
      () => answers.shift()?.() ?? Promise.resolve([]),
    );
    await click("Add Maps…");
    await waitFor(() => expect(shell.openComposite.others).toHaveLength(1));
    await waitFor(() =>
      expect(dialog.getByRole("button", { name: "Join" })).toHaveProperty("disabled", false),
    );
    await click("Join");
    expect((await dialog.findByRole("alert")).textContent).toBe("No room.");
    await click("Join");
    within(await screen.findByRole("dialog", { name: "Composite map created" })).getByText(
      "One tree.",
    );
  });
});
