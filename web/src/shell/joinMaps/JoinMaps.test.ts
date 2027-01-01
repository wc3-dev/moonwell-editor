// @vitest-environment jsdom
import { cleanup, fireEvent, screen, waitFor, within } from "@testing-library/svelte";
import { flushSync } from "svelte";
import { afterEach, describe, expect, it } from "vitest";
import type { JoinMapsArgs } from "../../bridge/index.ts";
import { answered, mapAt, refused } from "../../bridge/testing.ts";
import { type Answers, press, showWindow, stateOf } from "../testing.ts";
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
const made = "C:\\Maps\\Joined.w3x";
const [summer, snow] = Object.keys(maps) as [string, string];

/** The window with the dialog open. */
async function ask(own: Answers = {}) {
  const all = await showWindow({
    "newMap.askPieces": () => answered([summer, snow]),
    "newMap.piece": ({ path }: { path: keyof typeof maps }) =>
      maps[path] ? answered(maps[path]) : refused("mapFile", `${path} is no map.`),
    "newMap.join": () => answered({ path: made, notes: [] }),
    ...own,
  });
  all.shell.command("joinMaps").run();
  flushSync();
  const dialog = within(await screen.findByRole("dialog", { name: "Join maps" }));
  const button = (name: string) => dialog.getByRole<HTMLButtonElement>("button", { name });
  const click = (name: string, role = "button") =>
    fireEvent.click(dialog.getByRole(role, { name }));
  const joined = () => all.asked("newMap.join") as JoinMapsArgs[];
  /** Adds both maps. */
  async function add(): Promise<void> {
    await click("Add Maps…");
    await dialog.findByRole("button", { name: "Snow.w3x" });
    await waitFor(() => expect(button("Create").disabled).toBe(false));
  }
  return { ...all, dialog, button, click, joined, add };
}

const isGone = () => waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());

describe("joining maps", () => {
  it("lays them side by side, and opens the map that they make", async () => {
    const { add, asked, button, click, dialog, joined } = await ask();
    expect(button("Create").disabled).toBe(true);
    await add();
    dialog.getByText(/Size: 128 × 64/);
    await click("Create");
    await isGone();
    const { playable: part } = maps[summer as keyof typeof maps];
    const plain = { part, bottom: 0, turns: 0, mirrored: false, levels: 0 };
    expect(joined()).toEqual([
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
    const { add, button, click, dialog, joined } = await ask();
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
    const [args] = joined();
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
    const { joining } = shell;
    const at = () => joining.pieces.map(({ left, bottom }) => [left, bottom]);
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
    expect(joining.pieces[0]?.part).toEqual({ left: 16, bottom: 4, right: 58, top: 56 });

    await fireEvent.keyDown(box, { key: "Delete" });
    expect(joining.pieces.map(({ map }) => map.path)).toEqual([snow]);
  });

  it("says what could not be read, and keeps the others", async () => {
    const { click, dialog, shell } = await ask({
      "newMap.askPieces": () => answered(["C:\\No.w3x", summer]),
    });
    await click("Add Maps…");
    expect((await dialog.findByRole("alert")).textContent).toBe("C:\\No.w3x is no map.");
    await waitFor(() => expect(shell.joining.pieces.map(({ map }) => map.path)).toEqual([summer]));
  });

  it("says what is not in the new map as it was", async () => {
    const { add, asked, click } = await ask({
      "newMap.join": () => answered({ path: made, notes: ["Two trees were left out."] }),
    });
    await add();
    await click("Create");
    const done = within(await screen.findByRole("dialog", { name: "Maps joined" }));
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
    shell.command("joinMaps").run();
    await screen.findByRole("dialog", { name: "Join maps" });
    expect(shell.joining.pieces.map(({ turns }) => turns)).toEqual([0, 3]);
  });

  it("does not make a map that is too large", async () => {
    const { add, button, dialog, shell } = await ask();
    await add();
    const [first] = shell.joining.pieces;
    if (first) shell.joining.set({ ...first, left: 900 });
    await dialog.findByText("Too large: at most 468 × 468 can be played on.");
    expect(button("Create").disabled).toBe(true);
  });

  it("takes the open map, and paths where the core has no dialogs of the system's", async () => {
    const { answers, asked, click, dialog, joined, button } = await ask({
      "map.current": () => answered({ map: { ...mapAt(summer) }, state: stateOf(1) }),
      "newMap.askPieces": () => refused("noDialogs"),
      "newMap.join": () => refused("noDialogs"),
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
    answers["newMap.join"] = () => answered({ path: "D:\\New.w3x", notes: [] });
    await click("Create");
    await isGone();
    expect(joined().at(-1)?.path).toBe("D:\\New");
  });
});
