// @vitest-environment jsdom
import { beforeEach, describe, expect, it, vi } from "vitest";
import { connect, type MapState } from "../bridge/index.ts";
import { answered, FakeCore, refused } from "../bridge/testing.ts";
import type { Notice } from "../controls/index.ts";
import { typing } from "../controls/index.ts";
import { Session } from "./session.svelte.ts";

type Answer = ReturnType<typeof answered>;

const infoOf = (path: string) => ({ name: path, path, archive: false, title: null, problems: [] });
const stateOf = (version: number, dirty = false): MapState => ({
  dirty,
  canUndo: dirty,
  canRedo: false,
  parts: { objects: { version, changes: dirty ? 1 : 0 } },
});
const changed = (state: MapState) => ({ event: "map.changed", payload: state });

let core: FakeCore;
let session: Session;
let answers: Record<string, (args: never) => Answer>;
let said: (Notice & { text: string })[];

beforeEach(() => {
  let version = 0;
  answers = {
    "map.current": () => answered(null),
    "map.open": ({ path }: { path: string }) => answered(infoOf(path), changed(stateOf(++version))),
  };
  core = new FakeCore(({ command, args }) => answers[command]?.(args as never));
  connect(core);
  said = [];
  session = new Session((text, options) => said.push({ text, ...options }));
});

const asked = (command: string) =>
  core.asked.filter((each) => each.command === command).map((each) => each.args);

/** Opens A, then has an edit in it that is not saved, which the core will not drop unless told to. */
async function editA(): Promise<void> {
  await session.open("A");
  core.tell(changed(stateOf(7, true)));
  const open = answers["map.open"] as (args: { path: string; discard: boolean }) => Answer;
  answers["map.open"] = (args: { path: string; discard: boolean }) =>
    args.discard || !session.map?.state.dirty ? open(args) : refused("unsaved");
}

/** What a dialog asks, once it does. */
async function question<About extends string>(about: About) {
  await vi.waitFor(() => expect(session.question?.about).toBe(about));
  return session.question as Extract<Session["question"], { about: About }>;
}

describe("opening a map", () => {
  it("shows what it is and where it stands at once", async () => {
    const seen: (string | undefined)[] = [];
    const open = session.open("A");
    expect(session.opening).toBe(true);
    await open;
    seen.push(session.map?.info.path);
    answers["map.open"] = () => answered(infoOf("B"), changed(stateOf(2)));

    const second = session.open("B");
    await vi.waitFor(() => expect(asked("map.open")).toHaveLength(2));
    core.tell(changed(stateOf(2)));
    // The core has said where B stands, not yet that it is B.
    seen.push(`${session.map?.info.path}${session.map?.state.parts.objects?.version}`);
    await second;
    seen.push(`${session.map?.info.path}${session.map?.state.parts.objects?.version}`);

    expect(seen).toEqual(["A", "A1", "B2"]);
    expect(session.opening).toBe(false);
  });

  it("that cannot be opened says why, and leaves the open one", async () => {
    answers["map.open"] = () => refused("mapFile", "There is no map at X.");
    await session.open("X");
    expect(session.problem).toBe("There is no map at X.");
    expect(session.map).toBeNull();

    answers["map.open"] = ({ path }: { path: string }) =>
      path === "A" ? answered(infoOf("A"), changed(stateOf(1))) : refused("mapFile", "No.");
    await session.open("A");
    expect(session.problem).toBe("");
    await session.open("X");

    expect(session.map?.info.path).toBe("A");
    expect(said).toEqual([{ text: "No.", warn: true }]);
  });

  it("asks the core's window for it, and opens nothing when the user picks none", async () => {
    answers["map.ask"] = ({ archive }: { archive: boolean }) => answered(archive ? "A.w3x" : null);
    await session.ask(false);
    expect(asked("map.open")).toEqual([]);
    await session.ask(true);
    expect(asked("map.open")).toEqual([{ path: "A.w3x", discard: false }]);
  });

  it("asks for its path where the core has no window", async () => {
    answers["map.ask"] = () => refused("noDialogs");
    await session.ask(false);
    expect(session.question).toEqual({ about: "path" });
  });

  it("starts with the one the core has open, for a page loaded again", async () => {
    answers["map.current"] = () => answered({ map: infoOf("A"), state: stateOf(3, true) });
    await session.start();
    expect(session.map).toEqual({ info: infoOf("A"), state: stateOf(3, true) });
  });

  it("starts with the one the program was given", async () => {
    answers["map.startup"] = () => answered("A");
    await session.openFirst();
    expect(session.map?.info.path).toBe("A");
  });
});

describe("edits that are not saved", () => {
  beforeEach(editA);

  it("stay when the user cancels opening another map", async () => {
    const open = session.open("B");
    (await question("unsaved")).answer("cancel");
    await open;

    expect(session.map?.info.path).toBe("A");
    expect(session.map?.state.dirty).toBe(true);
    expect(session.question).toBeNull();
  });

  it("go when the user discards them, and only then is the core told to drop them", async () => {
    const open = session.open("B");
    (await question("unsaved")).answer("discard");
    await open;

    expect(session.map?.info.path).toBe("B");
    expect(asked("map.open").slice(1)).toEqual([
      { path: "B", discard: false },
      { path: "B", discard: true },
    ]);
  });

  it("are saved first when the user says so", async () => {
    answers["map.save"] = () =>
      answered({ written: ["war3map.w3u"], backup: "", note: "" }, changed(stateOf(7)));
    const open = session.open("B");
    (await question("unsaved")).answer("save");
    await open;

    expect(core.names.slice(-3)).toEqual(["map.open", "map.save", "map.open"]);
    expect(asked("map.open").at(-1)).toEqual({ path: "B", discard: false });
    expect(session.map?.info.path).toBe("B");
  });

  it("stay when they could not be saved", async () => {
    answers["map.save"] = () => refused("mapFile", "The disk is full.");
    const open = session.open("B");
    (await question("unsaved")).answer("save");
    await open;

    expect(session.map?.info.path).toBe("A");
    expect(said).toEqual([{ text: "Not saved: The disk is full.", warn: true }]);
  });
});

describe("a save", () => {
  beforeEach(() => session.open("A"));

  it("says what it wrote and where the backup is", async () => {
    answers["map.save"] = () =>
      answered({
        written: ["war3map.w3u", "war3map.wts"],
        backup: "C:\\Maps\\A.backup\\2026-12-23 12-00-00",
        note: "",
      });

    expect(await session.save()).toBe(true);

    expect(said).toEqual([
      {
        text: "Saved 2 files · backup in A.backup\\2026-12-23 12-00-00",
        warn: false,
        more: "war3map.w3u\nwar3map.wts\nBackup: C:\\Maps\\A.backup\\2026-12-23 12-00-00",
      },
    ]);
  });

  it("warns with the core's note, and says when there was nothing to do", async () => {
    answers["map.save"] = () => answered({ written: ["a"], backup: "", note: "Mind this." });
    await session.save();
    answers["map.save"] = () => answered({ written: [], backup: "", note: "" });
    await session.save();

    expect(said.map(({ text, warn }) => [text, warn])).toEqual([
      ["Saved 1 file · Mind this.", true],
      ["Nothing to save", false],
    ]);
  });

  it("comes after what is still in a box", async () => {
    answers["map.save"] = () => answered({ written: [], backup: "", note: "" });
    answers["map.undo"] = () => answered(true);
    const stop = typing(() => void session.undo());
    await session.save();
    stop();

    expect(core.names.slice(-2)).toEqual(["map.undo", "map.save"]);
  });

  it("of a map that changed on disk asks, and reads the map again only when told to", async () => {
    answers["map.save"] = () => refused("changedOnDisk", "war3map.w3u changed.");
    let dirty = true;
    answers["map.reload"] = ({ discard }: { discard: boolean }) => {
      if (dirty && !discard) return refused("unsaved");
      dirty = false;
      return answered(infoOf("A"), changed(stateOf(9)));
    };

    expect(await session.save()).toBe(false);
    expect(session.question).toEqual({ about: "changedOnDisk", text: "war3map.w3u changed." });
    const reload = session.reload();
    const asks = await question("unsaved");
    expect(asks.canSave).toBe(false);
    asks.answer("discard");
    await reload;

    expect(session.map?.state).toEqual(stateOf(9));
    expect(said.at(-1)?.text).toBe("Reloaded the map from disk");
  });
});

describe("undo and redo", () => {
  it("say what they did, or that there was nothing", async () => {
    answers["map.undo"] = () => answered(true);
    answers["map.redo"] = () => answered(false);
    await session.undo();
    await session.redo();
    answers["map.redo"] = () => refused("noMap", "No map is open.");
    await session.redo();

    expect(said.map(({ text }) => text)).toEqual(["Undone", "Nothing to redo", "No map is open."]);
  });
});
