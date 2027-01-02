import { expect, test } from "vitest";
import { connect } from "../bridge/index.ts";
import { answered, FakeCore } from "../bridge/testing.ts";
import { loadMemory, remembered, rememberInList } from "./memory.svelte.ts";

type Args = { key: string; within?: string[]; value?: unknown; remove?: string; add?: string };

/** What is in `state.json`, which both windows have. */
let state: Record<string, unknown> = {};

/** A core that changes the file as the real one does. */
function folderCore(): FakeCore {
  return new FakeCore(({ command, args }) => {
    if (!command.startsWith("settings.keep")) return answered();
    const { key, within = [], value, remove, add } = args as Args;
    const way = [key, ...within];
    const last = way.pop() as string;
    let at = state;
    for (const each of way) {
      at[each] ??= {};
      at = at[each] as Record<string, unknown>;
    }
    if (command === "settings.keep") at[last] = value;
    else {
      const left = ((at[last] ?? []) as string[]).filter((text) => text !== remove);
      at[last] = add === undefined ? left : [...left, add];
    }
    return answered();
  });
}

/** A window of the editor with the file as it is now: what remembers it once more, as it is another module by another address. */
async function aWindow(name: string): Promise<typeof import("./memory.svelte.ts")> {
  const window = await import(/* @vite-ignore */ `./memory.svelte.ts?${name}`);
  window.loadMemory(JSON.stringify(state));
  return window;
}

test("what one window keeps stays when another keeps something beside it", async () => {
  state = { favourites: { unit: ["udef"], item: ["igol"] }, tooltipColours: ["#111111"] };
  connect(folderCore());
  const [first, second] = [await aWindow("first"), await aWindow("second")];
  first.rememberInList(["favourites", "unit"], { add: "uhpm" });
  second.rememberInList(["favourites", "unit"], { add: "ugol" });
  second.rememberInList(["favourites", "unit"], { remove: "udef" });
  first.rememberInList(["tooltipColours"], { add: "#222222" });
  second.rememberInList(["tooltipColours"], { remove: "#111111" });
  first.remember(["areas", "showTerrain", "sizes", "shelf"], 300);
  second.remember(["areas", "showTerrain", "sizes", "contents"], 200);
  expect(state).toEqual({
    favourites: { unit: ["uhpm", "ugol"], item: ["igol"] },
    tooltipColours: ["#222222"],
    areas: { showTerrain: { sizes: { shelf: 300, contents: 200 } } },
  });
  expect([first, second].map((window) => window.remembered("areas"))).toEqual([
    { showTerrain: { sizes: { shelf: 300 } } },
    { showTerrain: { sizes: { contents: 200 } } },
  ]);
});

test("a list has a text once, and another in the place of the one that goes", () => {
  connect(folderCore());
  loadMemory('{"colours": ["a", "b", 3]}');
  const after = (change: { remove?: string; add?: string }) => {
    rememberInList(["colours"], change);
    return remembered("colours");
  };
  expect(after({ add: "b" })).toEqual(["a", "b", 3]);
  expect(after({ remove: "a", add: "c" })).toEqual(["c", "b", 3]);
  expect(after({ remove: "none", add: "d" })).toEqual(["c", "b", 3, "d"]);
  expect(after({ remove: "c", add: "d" })).toEqual(["b", 3, "d"]);
  loadMemory('{"colours": "none"}');
  expect(after({ add: "a" })).toEqual(["a"]);
});
