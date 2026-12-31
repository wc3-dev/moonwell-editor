// @vitest-environment jsdom
import { cleanup, render } from "@testing-library/svelte";
import { flushSync } from "svelte";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { connect, filesChanged } from "../../bridge/index.ts";
import { answered, FakeCore, mapAt } from "../../bridge/testing.ts";
import { fakeScreen, footman } from "../../mapView/testing.ts";
import { settings } from "../../settings/index.ts";
import { useFolder } from "../../settings/testing.ts";
import { TypePictures } from "../typePictures.svelte.ts";
import TypePicture from "./TypePicture.svelte";

/** Whether a picture is there only once it is told to be done. */
const drawing = vi.hoisted(() => ({ waits: false, done: [] as (() => void)[] }));
vi.mock("../../mapView/index.ts", async (original) => ({
  ...(await original<object>()),
  ModelPictures: class {
    async draw({ path, mode }: { path: string; mode: string }, size: number) {
      const picture = `${path} in ${mode}, ${size}`;
      if (drawing.waits) await new Promise<void>((done) => drawing.done.push(done));
      return picture;
    }
  },
}));
type Told = (entries: { isIntersecting: boolean }[]) => void;
let watches: Told[];
let moveTo: (scale: number) => void;
beforeEach(() => {
  watches = [];
  Object.assign(drawing, { waits: false, done: [] });
  useFolder();
  vi.stubGlobal("devicePixelRatio", 1);
  moveTo = fakeScreen();
  // As a browser's: it tells once of what it begins to watch, and then only when that comes into view or leaves it.
  vi.stubGlobal(
    "IntersectionObserver",
    class {
      constructor(readonly tell: Told) {}
      observe() {
        watches.push(this.tell);
        queueMicrotask(() => this.tell([{ isIntersecting: true }]));
      }
      disconnect() {}
    },
  );
});
afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

function show() {
  const samples = [footman({ model: "Tree.mdl" })];
  connect(
    new FakeCore(({ command }) =>
      command === "settings.write" ? answered() : answered({ samples }),
    ),
  );
  const state = {
    dirty: false,
    canUndo: false,
    canRedo: false,
    title: null,
    options: null,
    parts: {},
  };
  const pictures = new TypePictures({ map: { id: 1, info: mapAt("C:\\Maps\\Sample"), state } });
  const props = { pictures, kind: "doodad", typeId: "tree", name: "Tree" } as const;
  const { container } = render(TypePicture, props);
  return () => container.querySelector("img")?.getAttribute("src") ?? container.textContent?.trim();
}

const changes: [string, change: () => void, picture: string][] = [
  ["another graphics mode", () => (settings.graphicsMode = "sd"), "Tree.mdl in sd, 56"],
  ["another theme", () => (settings.theme = "github-light"), "Tree.mdl in de, 56"],
  ["an import", () => filesChanged(["Any.wav"]), "Tree.mdl in de, 56"],
  ["a screen of another scale", () => moveTo(1.5), "Tree.mdl in de, 84"],
];

describe("a type's picture that stays in view", () => {
  it.each(changes)("shows after %s too", async (_, change, picture) => {
    const shown = show();
    await vi.waitFor(() => expect(shown()).toBe("Tree.mdl in de, 56"));
    change();
    flushSync();
    expect(shown()).toBe("Tree");
    await vi.waitFor(() => expect(shown()).toBe(picture));
  });

  it("shows after a change that came before it was drawn", async () => {
    drawing.waits = true;
    const shown = show();
    await vi.waitFor(() => expect(drawing.done).toHaveLength(1));
    settings.graphicsMode = "sd";
    flushSync();
    drawing.waits = false;
    drawing.done[0]?.();
    await vi.waitFor(() => expect(shown()).toBe("Tree.mdl in sd, 56"));
  });

  it("shows when it left and came back at once", async () => {
    drawing.waits = true;
    const shown = show();
    await vi.waitFor(() => expect(drawing.done).toHaveLength(1));
    settings.graphicsMode = "sd";
    flushSync();
    await vi.waitFor(() => expect(watches).toHaveLength(2));
    watches.at(-1)?.([{ isIntersecting: false }, { isIntersecting: true }]);
    drawing.waits = false;
    drawing.done[0]?.();
    await vi.waitFor(() => expect(shown()).toBe("Tree.mdl in sd, 56"));
  });
});
