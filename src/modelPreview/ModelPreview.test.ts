// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/svelte";
import { tick } from "svelte";
import { afterEach, beforeEach, describe, expect, it, type MockInstance, vi } from "vitest";
import { connect, mapRead } from "../bridge/index.ts";
import { answered, FakeCore } from "../bridge/testing.ts";
import type { ModelHost, ModelState, ShownModel } from "../mapView/index.ts";
import { settings } from "../settings/index.ts";
import { useFolder } from "../settings/testing.ts";
import ModelPreview from "./ModelPreview.svelte";

/** In place of what draws: what it was asked for, and what it tells. */
class View {
  static last: View;
  readonly canvas = document.createElement("canvas");
  readonly shown: ShownModel[] = [];
  readonly attach = () => () => {
    this.closed = true;
  };
  readonly play = vi.fn();
  readonly turn = vi.fn();
  readonly lower = vi.fn();
  readonly repaint = vi.fn();
  player = -1;
  closed = false;
  constructor(readonly host: ModelHost) {
    View.last = this;
  }
  show(shown: ShownModel): void {
    this.shown.push(shown);
  }
}
vi.mock("../mapView/index.ts", () => ({
  get ModelView() {
    return View;
  },
}));

const shows: ModelState = {
  status: "shows",
  animations: ["Stand", "", "Death"],
  playing: 0,
  missing: [],
  turning: true,
  lifted: false,
};
const tell = async (state: Partial<ModelState>) => {
  View.last.host.changed({ ...shows, ...state });
  await tick();
};

let read: MockInstance<FakeCore["read"]>;
beforeEach(() => {
  useFolder();
  const core = new FakeCore(() => answered());
  read = vi.spyOn(core, "read");
  connect(core);
});
afterEach(cleanup);

const show = (more: { texture?: string; choices?: boolean } = {}) =>
  render(ModelPreview, { path: "Tree.mdl", size: 240, ...more });
const button = (name: string) => screen.queryByRole("button", { name });

describe("a model's preview", () => {
  it("tells the view whether the user has a touchpad, as the settings say now", () => {
    show();
    expect(View.last.host.touchpad?.()).toBe(false);
    settings.cameraControls = "touchpad";
    expect(View.last.host.touchpad?.()).toBe(true);
  });

  it("shows the model as the graphics mode has it, and loads it anew when that is another", async () => {
    const { rerender, unmount } = show({ texture: "_" });
    await tick();
    settings.graphicsMode = "sd";
    await tick();
    await rerender({ path: "Tree.mdl", size: 300, texture: "Bark.blp" });
    expect(View.last.shown).toEqual([
      { path: "Tree.mdl", mode: "de", texture: null },
      { path: "Tree.mdl", mode: "sd", texture: null },
      { path: "Tree.mdl", mode: "sd", texture: "Bark.blp" },
    ]);
    await View.last.host.read("A b.blp", "hd", () => {});
    expect(read).toHaveBeenCalledWith(
      "/assets/file?path=A+b.blp&mode=hd",
      expect.anything(),
      expect.anything(),
    );
    unmount();
    expect(View.last.closed).toBe(true);
  });

  it("shows the map's file of the very path when it is to, with the textures of the mode", async () => {
    render(ModelPreview, { path: "Tree.mdx", size: 240, exact: true });
    await tick();
    await View.last.host.read("Tree.mdx", "hd", () => {});
    await View.last.host.read("Bark.blp", "hd", () => {});
    expect(read.mock.calls.map(([address]) => address)).toEqual([
      "/assets/file?path=Tree.mdx&mode=hd&exact=true",
      "/assets/file?path=Bark.blp&mode=hd",
    ]);
  });

  it("loads the model anew once a map is read again, whose own files may be others", async () => {
    show();
    await tick();
    mapRead();
    await tick();
    expect(View.last.shown.map(({ path }) => path)).toEqual(["Tree.mdl", "Tree.mdl"]);
  });

  it("is drawn again once the theme is another, on whose colour it stands", async () => {
    show();
    await tick();
    View.last.repaint.mockClear();
    settings.theme = "github-light";
    await tick();
    expect(View.last.repaint).toHaveBeenCalledOnce();
    expect(View.last.shown).toHaveLength(1);
  });

  it("says why it shows none, and which textures it misses", async () => {
    show();
    expect(screen.getByText("Loading model…")).toBeTruthy();
    await tell({ status: "notFound" });
    expect(screen.getByRole("alert").textContent?.trim()).toBe("No model at that path");
    await tell({ missing: ["A.blp", "B.blp"] });
    expect(screen.getByText("2 textures missing").title).toBe("A.blp\nB.blp");
    expect(screen.queryByRole("alert")).toBeNull();
  });

  it("shows the other model where the mode has none at the path, and says when it has neither", async () => {
    render(ModelPreview, { path: "Rock0.mdx", instead: "Rock.mdx", size: 240 });
    await tick();
    await tell({ status: "notFound" });
    expect(View.last.shown.map(({ path }) => path)).toEqual(["Rock0.mdx", "Rock.mdx"]);
    expect(screen.queryByRole("alert")).toBeNull();
    expect(View.last.canvas.getAttribute("aria-label")).toContain("Rock.mdx");
    await tell({ status: "notFound" });
    expect(screen.getByRole("alert").textContent?.trim()).toBe("No model at that path");
    expect(View.last.shown).toHaveLength(2);
    // Another mode may have the first.
    settings.graphicsMode = "sd";
    await tick();
    expect(View.last.shown.at(-1)).toMatchObject({ path: "Rock0.mdx", mode: "sd" });
  });

  it("can be turned and put down again once the user has moved it", async () => {
    show();
    await tell({});
    expect([button("Turn the model again"), button("Put the model back at its height")]).toEqual([
      null,
      null,
    ]);
    await tell({ turning: false, lifted: true });
    await fireEvent.click(button("Turn the model again") as Element);
    await fireEvent.click(button("Put the model back at its height") as Element);
    expect(View.last.turn).toHaveBeenCalledOnce();
    expect(View.last.lower).toHaveBeenCalledOnce();
  });

  it("starts in the settings' team colour, and takes another", async () => {
    useFolder({ settings: '{"objects.teamColor": "teal"}' });
    show({ choices: true });
    await tell({});
    expect(View.last.player).toBe(2);
    button("Team colour")?.focus();
    await fireEvent.click(button("Team colour") as Element);
    const blue = await screen.findByRole("radio", { name: "Player 2: Blue" });
    await waitFor(() => expect(document.activeElement?.role).toBe("radio"));
    await fireEvent.click(blue);
    expect(View.last.player).toBe(1);
    await waitFor(() => expect(document.activeElement).toBe(button("Team colour")));
    settings.teamColor = "purple";
    await tick();
    expect(View.last.player).toBe(3);
  });

  it("lists the model's animations", async () => {
    show({ choices: true });
    const box = screen.getByRole("combobox", { name: "Animation" });
    expect(box.textContent?.trim()).toBe("Animations…");
    await tell({ playing: 1 });
    expect(box.textContent?.trim()).toBe("Animation 1");
    await tell({ animations: [], playing: -1 });
    expect(box.textContent?.trim()).toBe("No animations");
  });
});
