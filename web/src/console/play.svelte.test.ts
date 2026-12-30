// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/svelte";
import { flushSync } from "svelte";
import { SvelteMap } from "svelte/reactivity";
import { afterEach, describe, expect, it } from "vitest";
import { connect } from "../bridge/index.ts";
import { answered, FakeCore, mapAt, refused } from "../bridge/testing.ts";
import { inTurn, type OpenMap, type Shell, typing } from "../controls/index.ts";
import { useFolder } from "../settings/testing.ts";
import { console } from "./index.ts";

afterEach(cleanup);

type Answer = ReturnType<typeof answered>;

/** The console over a core with a game, and a map that is open. */
function show(start: () => Answer = () => answered({ note: "" }), running = false) {
  const core = new FakeCore(({ command }) => {
    if (command === "play.state") return answered({ running, code: null });
    if (command !== "play.start") return answered();
    const answer = start();
    if (answer.ok) core.tell({ event: "play.changed", payload: { running: true, code: null } });
    return answer;
  });
  connect(core);
  useFolder({});
  const map = new SvelteMap<"open", OpenMap>();
  const said: [text: string, warn: boolean][] = [];
  /** What the subjects have to do before the map is saved or played. */
  const before = { done: Promise.resolve() };
  const made = console({
    get map() {
      return map.get("open") ?? null;
    },
    problems: [],
    warnings: [],
    say: (text: string, { warn = false } = {}) => void said.push([text, warn]),
    beforeSave: () => before.done,
  } as unknown as Shell);
  render(made.view.component, made.view.props);
  const command = (id: string) => {
    const found = made.commands.find((each) => each.id === id);
    if (!found) throw new Error(`No command ${id}.`);
    return found;
  };
  const open = (id = 1) =>
    map.set("open", { id, info: mapAt("Arena"), state: { dirty: true } as OpenMap["state"] });
  const ends = (code: number | null) => {
    core.tell({ event: "play.changed", payload: { running: false, code } });
    flushSync();
  };
  const asked = () => core.asked.map(({ command }) => command).filter((each) => /^play/.test(each));
  return { made, said, before, command, open, ends, asked };
}

const tab = () => screen.queryByRole("tab", { name: "Game" });
const lines = () =>
  screen
    .getAllByRole("listitem")
    .map((each) => each.textContent?.replace(/^.*[AP]M|^[\d:.]+/, "").trim());

it("a game that ends before the core has answered whether one runs is over", async () => {
  const { made, ends } = show(undefined, true);
  ends(null);
  await new Promise((resolve) => setTimeout(resolve, 5));
  expect(made.playing).toBe(false);
});

describe("playing the map", () => {
  it("starts the game with an open map, and says so, also in a tab of the console", async () => {
    const { made, said, command, open, ends } = show();
    expect(command("play").ready?.()).toBe(false);
    expect(tab()).toBeNull();
    open();
    expect(command("play").ready?.()).toBe(true);
    await command("play").run();
    flushSync();
    expect(made.playing).toBe(true);
    expect(said).toEqual([["Warcraft III starts with Arena, as it is now.", false]]);
    expect(made.open).toBe(false);
    ends(0);
    expect(made.playing).toBe(false);
    await fireEvent.click(tab() as HTMLElement);
    expect(lines()).toEqual([
      "Warcraft III starts with Arena, as it is now.",
      "The game was closed.",
    ]);
  });

  it("sends what is typed first", async () => {
    const { command, open, asked } = show();
    open();
    let sentAt = -1;
    const stop = typing(async () => {
      sentAt = asked().length;
    });
    await command("play").run();
    stop();
    expect(sentAt).toBe(1);
    expect(asked()).toEqual(["play.state", "play.start"]);
  });

  it("begins once the edits are made that wait for others", async () => {
    const { command, open, asked } = show();
    open();
    const { promise, resolve } = Promise.withResolvers<void>();
    void inTurn(() => promise);
    const playing = command("play").run();
    await new Promise((resolve) => setTimeout(resolve, 10));
    expect(asked()).toEqual(["play.state"]);
    resolve();
    await playing;
    expect(asked()).toEqual(["play.state", "play.start"]);
  });

  it("begins once the subjects have done what they have to, such as the minimap's picture", async () => {
    const { before, command, open, asked } = show();
    open();
    const { promise, resolve } = Promise.withResolvers<void>();
    before.done = promise;
    const playing = command("play").run();
    await new Promise((resolve) => setTimeout(resolve, 10));
    expect([asked(), command("play").ready?.()]).toEqual([["play.state"], false]);
    resolve();
    await playing;
    expect(asked()).toEqual(["play.state", "play.start"]);
  });

  it("does not begin with another map that was opened meanwhile", async () => {
    const { before, command, open, asked, said } = show();
    open();
    const { promise, resolve } = Promise.withResolvers<void>();
    before.done = promise;
    const playing = command("play").run();
    await new Promise((resolve) => setTimeout(resolve, 10));
    open(2);
    resolve();
    await playing;
    expect([asked(), said, command("play").ready?.()]).toEqual([["play.state"], [], true]);
  });

  it("warns of what a save would, of why it cannot, and of a game that ended with an error", async () => {
    let answer = answered({ note: "The script is old.\nA file is odd." });
    const { made, said, command, open, ends } = show(() => answer);
    open();
    await command("play").run();
    ends(1);
    answer = refused("gameOpen", "Warcraft III is open already.");
    await command("play").run();
    flushSync();
    expect(said.map(([, warn]) => warn)).toEqual([false, true, true]);
    expect(made.playing).toBe(false);
    await fireEvent.click(tab() as HTMLElement);
    expect(lines().slice(1)).toEqual([
      "The script is old.",
      "A file is odd.",
      expect.stringContaining("ended with an error (1)"),
      "Warcraft III is open already.",
    ]);
  });

  it("names the folder of the game's reports as Windows does", async () => {
    const { command, open, ends } = show();
    open();
    await command("play").run();
    ends(1);
    await fireEvent.click(tab() as HTMLElement);
    expect(lines().at(-1)).toBe(
      "The game ended with an error (1). Its reports are in Documents\\Warcraft III\\Errors.",
    );
  });

  it("can close a game, also one that was started before the page was loaded again", async () => {
    const { made, command, asked } = show(undefined, true);
    await waitFor(() => expect(made.playing).toBe(true));
    expect(command("stopGame").ready?.()).toBe(true);
    await command("stopGame").run();
    expect(asked()).toEqual(["play.state", "play.stop"]);
  });
});
