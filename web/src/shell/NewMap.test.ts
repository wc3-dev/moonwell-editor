// @vitest-environment jsdom
import { cleanup, fireEvent, screen, waitFor, within } from "@testing-library/svelte";
import { afterEach, describe, expect, it, vi } from "vitest";
import { answered, mapAt, refused } from "../bridge/testing.ts";
import { type Answers, press, showWindow, stateOf } from "./testing.ts";

afterEach(cleanup);

const tile = (id: string, name: string, buildable = true) => ({
  id,
  name,
  texture: `${id}.blp`,
  inMap: true,
  buildable,
});
const tilesets = [
  {
    letter: "L",
    name: "Lordaeron Summer",
    tiles: [tile("Ldrt", "Dirt"), tile("Lgrs", "Grass"), tile("Lrok", "Rock", false)],
    modes: ["sd", "hd", "de"],
  },
  {
    letter: "N",
    name: "Northrend",
    tiles: [tile("Ndrt", "Dirt"), tile("Nsnw", "Snow")],
    modes: ["sd", "hd", "de"],
  },
  { letter: "u", name: "Undercity", tiles: [tile("uCc1", "Dirt")], modes: ["hd", "de"] },
];
const plain = {
  width: 64,
  height: 64,
  tileset: "L",
  tile: "Ldrt",
  cliffLevel: 2,
  water: "none",
  randomHeights: false,
  lua: false,
  path: null,
};
const made = "C:\\Maps\\New.w3x";

/** The window with the dialog open, its tilesets there. */
async function ask(own: Answers = {}) {
  const all = await showWindow({
    "newMap.tilesets": () => answered(tilesets),
    "newMap.make": () => answered(made),
    ...own,
  });
  await press("n", { ctrlKey: true });
  const dialog = within(await screen.findByRole("dialog", { name: "New map" }));
  await dialog.findByRole("button", { name: "Dirt" });
  const click = (name: string, role = "button") =>
    fireEvent.click(dialog.getByRole(role, { name }));
  async function pick(name: string, option: string): Promise<void> {
    const box = dialog.getByRole("combobox", { name });
    await fireEvent.keyDown(box, { key: "Enter" });
    const choice = await screen.findByRole("option", { name: option });
    await fireEvent.pointerUp(choice, { pointerType: "mouse" });
  }
  return { ...all, dialog, click, pick };
}

const isGone = () => waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());

describe("a new map", () => {
  it("is as World Editor's until something else is picked, and opens once it is made", async () => {
    const { asked, click, dialog } = await ask();
    dialog.getByText("Playable area: 52 × 52");
    await click("Create");
    await isGone();
    expect(asked("newMap.make")).toEqual([plain]);
    expect(asked("map.open")).toEqual([{ path: made, discard: false }]);
  });

  it("is made only once the user has said what happens to the edits of the open one", async () => {
    let dirty = true;
    const { asked, click, shell } = await ask({
      "map.current": () => answered({ map: mapAt("A"), state: stateOf(1, dirty) }),
      "map.save": () => {
        dirty = false;
        return answered({ written: ["war3map.w3i"], removed: [], backup: "", note: "" });
      },
    });
    const choose = async (name: string) => {
      const box = await screen.findByRole("dialog", { name: /changes/i });
      await fireEvent.click(within(box).getByRole("button", { name }));
      await waitFor(() => expect(shell.session.question).toBeNull());
    };
    await click("Create");
    await choose("Cancel");
    await waitFor(() => expect(asked("newMap.make")).toEqual([]));
    expect(shell.dialog).toBe("newMap");

    await click("Create");
    await choose("Discard");
    await isGone();
    expect(asked("newMap.make")).toHaveLength(1);
    expect(asked("map.open")).toEqual([{ path: made, discard: true }]);
  });

  it("cannot be cancelled while it is made", async () => {
    const { click, core, dialog, shell } = await ask();
    const reply = core.reply.bind(core);
    let come = () => {};
    vi.spyOn(core, "reply").mockImplementation((id, answer) => {
      if ("result" in answer && answer.result === made) come = () => reply(id, answer);
      else reply(id, answer);
    });
    await click("Create");
    await waitFor(() => expect(core.names).toContain("newMap.make"));
    expect(dialog.getByRole<HTMLButtonElement>("button", { name: "Cancel" }).disabled).toBe(true);
    await press("Escape");
    expect(shell.dialog).toBe("newMap");
    await waitFor(() => {
      come();
      expect(shell.dialog).toBeNull();
    });
  });

  it("says when it won't be a melee map, as no town can be at its start location", async () => {
    const { click, dialog } = await ask();
    const said = () => dialog.queryByText(/won't be a melee map/)?.textContent ?? "";
    expect(said()).toBe("");
    await click("Rock");
    expect(said()).toMatch(/^No town can stand on this tile/);
    await click("Deep", "radio");
    expect(said()).toMatch(/^The start location stands in the water/);
    await click("None", "radio");
    await click("Grass");
    expect(said()).toBe("");
  });

  it("has what is picked", async () => {
    const { asked, click, dialog, pick } = await ask();
    await pick("Width", "128");
    dialog.getByText("Playable area: 116 × 52");
    await pick("Tileset", "Northrend");
    await click("Snow");
    await pick("Cliff level", "5");
    await click("Shallow", "radio");
    await click("Lua", "radio");
    await click("Uneven ground", "checkbox");
    await click("Create");
    await isGone();
    const args = { width: 128, tileset: "N", tile: "Nsnw", cliffLevel: 5, water: "shallow" };
    expect(asked("newMap.make")).toEqual([{ ...plain, ...args, lua: true, randomHeights: true }]);
  });

  it("marks a tileset that Classic has no textures of", async () => {
    const { dialog, pick } = await ask();
    const tileset = () => dialog.getByRole("combobox", { name: "Tileset" }).textContent?.trim();
    expect(tileset()).toBe("Lordaeron Summer");
    await pick("Tileset", "Undercity HD");
    expect(tileset()).toMatch(/^Undercity\s*HD$/);
  });

  it("is not made when the user does not say where it goes", async () => {
    const { asked, click, dialog } = await ask({ "newMap.make": () => answered(null) });
    await click("Create");
    await waitFor(() => expect(asked("newMap.make")).toHaveLength(1));
    await dialog.findByRole("button", { name: "Create" });
    expect(asked("map.open")).toEqual([]);
  });

  it("goes where the user types when there is no dialog of the system's, and says what is wrong", async () => {
    const { answers, asked, click, dialog } = await ask({
      "newMap.make": () => refused("noDialogs"),
    });
    await click("Create");
    const path = await dialog.findByRole("textbox");
    expect((dialog.getByRole("button", { name: "Create" }) as HTMLButtonElement).disabled).toBe(
      true,
    );
    await fireEvent.input(path, { target: { value: " D:\\New " } });
    answers["newMap.make"] = () => refused("mapExists", "There is one.");
    await click("Create");
    expect((await dialog.findByRole("alert")).textContent).toBe("There is one.");
    answers["newMap.make"] = () => answered("D:\\New.w3x");
    await click("Create");
    await isGone();
    expect(asked("newMap.make").at(-1)).toEqual({ ...plain, path: "D:\\New" });
    expect(asked("map.open")).toEqual([{ path: "D:\\New.w3x", discard: false }]);
  });
});
