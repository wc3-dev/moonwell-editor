// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/svelte";
import { flushSync } from "svelte";
import { afterEach, describe, expect, it, vi } from "vitest";
import type { Scene } from "../../bridge/index.ts";
import { answered, refused } from "../../bridge/testing.ts";
import { type Desk, type Given, openTerrain } from "../desk.svelte.testing.ts";
import { GroundEdits } from "./groundEdits.svelte.ts";
import SizeSection from "./SizeSection.svelte";
import TilesetSection from "./TilesetSection.svelte";
import { hasTileset, tileset } from "./testing.ts";

const sections = { size: SizeSection, tileset: TilesetSection };

let desk: Desk;
let edits: GroundEdits;
/** Takes away the section that shows. */
let leave: () => void;
afterEach(() => {
  cleanup();
  desk.stop();
});

function show(section: keyof typeof sections): void {
  leave = render(sections[section], { edits, editor: desk.editor }).unmount;
}
/** Opens a section of the settings of a map. */
async function open(section: keyof typeof sections, given: Given = {}): Promise<void> {
  desk = await openTerrain(given);
  edits = new GroundEdits();
  show(section);
}
const box = (name: string) => screen.getByRole<HTMLInputElement>("textbox", { name });
const type = async (name: string, text: string) => {
  await fireEvent.input(box(name), { target: { value: text } });
  await fireEvent.blur(box(name));
};
const button = (name: string) => screen.getByRole<HTMLButtonElement>("button", { name });
const press = (name: string) => fireEvent.click(button(name));
const sent = (count: number) => waitFor(() => expect(desk.sent).toHaveLength(count));

/** Every tile is played on but those at the edge of a map of 16 by 16. */
const bounds: Scene["bounds"] = {
  playable: { left: -896, bottom: -896, right: 896, top: 896 },
  camera: { left: 0, bottom: 0, right: 0, top: 0 },
};

describe("the map's size", () => {
  const outside = { left: 1, bottom: 1, right: 1, top: 1 };
  const added = (left: number, bottom: number, right: number, top: number) => ({
    addLeft: left,
    addBottom: bottom,
    addRight: right,
    addTop: top,
  });
  /** Drags an edge or a corner so many pixels, of which a tile has 18.15. */
  async function drag(grip: string, x: number, y: number): Promise<void> {
    const at = document.querySelector(`[data-grip="${grip}"]`) as Element;
    await fireEvent.pointerDown(at, { button: 0, clientX: 100, clientY: 100 });
    await fireEvent.pointerMove(at, { clientX: 100 + x, clientY: 100 + y });
    await fireEvent.pointerUp(at);
    // It is let go: the pointer goes on without it.
    await fireEvent.pointerMove(at, { clientX: 0, clientY: 0 });
  }

  it("is dragged with its ratio locked until the user unlocks it", async () => {
    await open("size", { scene: { bounds } });
    const lock = button("Lock aspect ratio");
    expect(lock.getAttribute("aria-pressed")).toBe("true");
    screen.getByText("14 × 14 tiles are played on.");
    await drag("1 0", 290, 0);
    expect([box("Width").value, box("Height").value]).toEqual(["32", "32"]);
    screen.getByText("30 × 30 tiles are played on.");
    await fireEvent.click(lock);
    // The map is shown smaller now, so that the frame fits.
    await drag("0 1", 0, -313);
    expect([box("Width").value, box("Height").value]).toEqual(["32", "64"]);
    expect(desk.sent).toEqual([]);
    await press("Apply");
    await sent(1);
    expect(desk.sent).toEqual([["setBounds", { ...added(0, 8, 16, 40), ...outside }]]);
  });

  it("is sent with what is typed, once it is applied, and nothing waits then", async () => {
    await open("size", { scene: { bounds } });
    expect([button("Apply").disabled, button("Discard").disabled]).toEqual([true, true]);
    await type("Width", "64");
    expect(box("Height").value).toBe("64");
    await type("Left", "4");
    screen.getByText("59 × 62 tiles are played on.");
    await press("Apply");
    await sent(1);
    const margins = { ...outside, left: 4 };
    expect(desk.sent).toEqual([["setBounds", { ...added(24, 24, 24, 24), ...margins }]]);
    // The core of the test leaves the map as it was.
    await waitFor(() => expect(box("Width").value).toBe("16"));
    expect(button("Apply").disabled).toBe(true);
  });

  it("waits while another part shows, until it is discarded or the settings close", async () => {
    await open("size", { scene: { bounds } });
    await press("Lock aspect ratio");
    await type("Width", "64");
    leave();
    show("size");
    expect([box("Width").value, box("Height").value]).toEqual(["64", "16"]);
    expect(button("Lock aspect ratio").getAttribute("aria-pressed")).toBe("false");
    await press("Discard");
    expect(box("Width").value).toBe("16");
    expect(button("Lock aspect ratio").getAttribute("aria-pressed")).toBe("true");
    await type("Width", "64");
    leave();
    edits.drop();
    show("size");
    expect(box("Width").value).toBe("16");
    expect(desk.sent).toEqual([]);
  });

  it("is what the map has once that is another one, as after an undo", async () => {
    await open("size", { scene: { bounds } });
    await type("Width", "64");
    const { scene } = desk.editor.drawn;
    const playable = { left: -896, bottom: -896, right: 768, top: 896 };
    await desk.changed({
      scene: { ...scene, number: 2, bounds: { ...bounds, playable } } as Scene,
    });
    expect([box("Width").value, box("Right").value]).toEqual(["16", "2"]);
    expect(button("Apply").disabled).toBe(true);
  });

  it("says that what stands on ground that goes is removed", async () => {
    const wide = { playable: { ...bounds?.playable, right: 7040 }, camera: bounds?.camera };
    await open("size", { scene: { bounds: wide as Scene["bounds"], columns: 65 } });
    const warns = () => screen.queryByText(/is removed with it/);
    expect(warns()).toBeNull();
    await press("Lock aspect ratio");
    await type("Width", "32");
    expect(warns()).toBeTruthy();
  });

  it("is sent with what an arrow beside a number has just set", async () => {
    await open("size", { scene: { bounds } });
    await fireEvent.click(screen.getAllByRole("button", { name: "One more" })[0] as Element);
    await fireEvent.pointerDown(button("Apply"));
    await waitFor(() => expect(button("Apply").disabled).toBe(false));
    await press("Apply");
    await sent(1);
  });

  it("waits on with what is wrong when it is refused", async () => {
    const answers = { "terrain.setBounds": () => refused("badSize", "That is too small.") };
    await open("size", { scene: { bounds }, answers });
    await type("Top", "3");
    await press("Apply");
    expect((await screen.findByRole("alert")).textContent).toBe("That is too small.");
    expect([box("Top").value, button("Apply").disabled]).toEqual(["3", false]);
  });

  it("cannot be another in a map without its info file", async () => {
    await open("size", { scene: { bounds: null } });
    screen.getByText("The map has no info file, so its bounds are not known.");
    expect(button("Apply").disabled).toBe(true);
  });

  it("is not said to be unknown while the map is read, and has its ratio locked then", async () => {
    desk = await openTerrain({ scene: { bounds } });
    edits = new GroundEdits();
    desk.openAnother();
    show("size");
    expect(screen.queryByText(/has no info file/)).toBeNull();
    screen.getByText("Drawing the map…");
    const lock = await screen.findByRole("button", { name: "Lock aspect ratio" });
    expect(lock.getAttribute("aria-pressed")).toBe("true");
  });

  it("leaves alone what is changed after the user went and came back, while one is applied", async () => {
    await open("size", { scene: { bounds } });
    await type("Width", "64");
    // The map takes its time to be drawn.
    let drawn = () => {};
    vi.spyOn(desk.editor.drawn, "caughtUp").mockReturnValue(
      new Promise((done) => {
        drawn = done;
      }),
    );
    await press("Apply");
    leave();
    show("size");
    await type("Width", "32");
    drawn();
    await new Promise((done) => setTimeout(done, 20));
    expect(box("Width").value).toBe("32");
  });
});

describe("the tileset", () => {
  const listed = () =>
    screen
      .getAllByRole("listitem")
      .map((each) => each.textContent?.trim().replace(/\s+/g, " ") ?? "");
  const takeOut = (at: number, detail = 1) =>
    fireEvent.click(screen.getAllByRole("button", { name: "Take out" })[at] as Element, { detail });

  it("marks the textures that Classic graphics do not have", async () => {
    await open("tileset", { answers: hasTileset });
    await screen.findByText("Dirt");
    expect(listed()).toEqual(["Dirt 5", "Grass HD 1", "Dirt Cliff DE 1", "Grass Cliff 0"]);
  });

  it("is sent with what the ground gets for a tile taken off", async () => {
    await open("tileset", { answers: hasTileset });
    await screen.findByText("Dirt");
    expect(button("Apply").disabled).toBe(true);
    await takeOut(0);
    // Some of the ground has it.
    screen.getByRole("region", { name: "Replacements" });
    await press("Apply");
    await sent(1);
    const plan = { tileset: "L", tiles: ["Lgrs"], cliffs: ["CLdi", "CLgr"] };
    expect(desk.sent).toEqual([
      ["setTileset", { ...plan, replaceTiles: { Ldrt: "Lgrs" }, replaceCliffs: {} }],
    ]);
    await waitFor(() => expect(button("Apply").disabled).toBe(true));
  });

  it("loses one tile to a double click on its cross, and not the next, which is under the mouse by then", async () => {
    await open("tileset", { answers: hasTileset });
    await screen.findByText("Dirt");
    await takeOut(1);
    await takeOut(1, 2);
    expect(listed()).toEqual(["Dirt 5", "Dirt Cliff DE 1", "Grass Cliff 0"]);
  });

  it("waits while another part shows, until it is discarded", async () => {
    await open("tileset", { answers: hasTileset });
    await screen.findByText("Dirt");
    await takeOut(0);
    leave();
    show("tileset");
    flushSync();
    expect(listed()[0]).toBe("Grass HD 1");
    await press("Discard");
    expect(listed()[0]).toBe("Dirt 5");
    expect(desk.sent).toEqual([]);
  });

  it("has a tile once that the map lists twice, with the corners of both", async () => {
    const twice = { ...tileset, tiles: [...tileset.tiles, { id: "Ldrt", corners: 2 }] };
    await open("tileset", { answers: { "terrain.tileset": () => answered(twice) } });
    await screen.findByText("Dirt Cliff");
    expect(listed()).toHaveLength(4);
    expect(listed()[0]).toBe("Dirt 7");
  });
});
