// @vitest-environment jsdom
import { beforeEach, describe, expect, it, vi } from "vitest";
import { part, readings } from "../bridge/index.ts";
import { answered, type FakeCore, mapAt, refused } from "../bridge/testing.ts";
import type { Notice } from "../controls/index.ts";
import { inTurn, typing } from "../controls/index.ts";
import { useFolder } from "../settings/testing.ts";
import { Session } from "./session.svelte.ts";
import { type Answers, aCore, askedOf, changed, stateOf } from "./testing.ts";

type Answer = ReturnType<typeof answered>;

let core: FakeCore;
let session: Session;
let answers: Answers;
let said: (Notice & { text: string })[];
/** Whether each map that was opened was another one to the user. */
let opened: boolean[];
let beforeSave: ReturnType<typeof vi.fn<() => Promise<void>>>;

beforeEach(() => {
  ({ core, answers } = aCore());
  useFolder();
  said = [];
  opened = [];
  beforeSave = vi.fn(async () => {});
  session = new Session((text, options) => said.push({ text, ...options }), {
    opened: (another) => opened.push(another),
    beforeSave,
  });
});

const asked = (command: string) => askedOf(core, command);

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

describe("edits that wait for others", () => {
  /** Begins an edit that the core has not answered yet. Gives what answers it. */
  function edit() {
    const { promise, resolve } = Promise.withResolvers<void>();
    void inTurn(() => promise);
    return resolve;
  }
  /** What the core is asked for by what is done during such an edit: before the edit is made, and after it. */
  async function during(does: () => Promise<unknown>, ...commands: string[]) {
    const count = () => commands.flatMap(asked).length;
    const made = edit();
    const done = does();
    await new Promise((resolve) => setTimeout(resolve, 10));
    const before = count();
    made();
    await done;
    return [before, count()];
  }

  it("are made before an undo, a redo, a save, or reading the map again or another one", async () => {
    await session.open("A");
    const saved = { written: [], note: "" };
    Object.assign(answers, {
      "map.undo": () => answered(true),
      "map.redo": () => answered(true),
      "map.save": () => answered(saved),
      "map.saveAs": () => answered({ map: mapAt("B"), report: saved }),
      "map.reload": () => answered(mapAt("A"), changed(stateOf(9))),
    });
    expect(await during(session.undo, "map.undo")).toEqual([0, 1]);
    expect(await during(session.redo, "map.redo")).toEqual([0, 1]);
    // They take nothing.
    expect([...asked("map.undo"), ...asked("map.redo")]).toEqual([{}, {}]);
    expect(await during(session.save, "map.save")).toEqual([0, 1]);
    expect(await during(() => session.saveAs("B"), "map.saveAs")).toEqual([0, 1]);
    expect(await during(session.reloadAnyway, "map.reload")).toEqual([0, 1]);
    expect(await during(session.reload, "map.reload")).toEqual([1, 2]);
    expect(await during(() => session.open("C"), "map.open")).toEqual([1, 2]);
  });

  it("have nothing else begin meanwhile that would be done with another map", async () => {
    await session.open("A");
    const made = edit();
    const opens = [session.open("B"), session.open("C")];
    const busy = session.busy;
    made();
    await Promise.all(opens);
    expect([busy, session.busy, session.map?.info.path]).toEqual([true, false, "B"]);
    expect(asked("map.open")).toHaveLength(2);
  });

  it("are saved with none of the next map's: a save does nothing while that one waits for them", async () => {
    await session.open("A");
    const made = edit();
    const opens = session.open("B");
    expect(await session.save()).toBe(false);
    made();
    await opens;
    expect(asked("map.save")).toEqual([]);
    expect(session.map?.info.path).toBe("B");
  });
});

describe("opening a map", () => {
  it("shows what it is and where it stands at once", async () => {
    const seen: (string | undefined)[] = [];
    const open = session.open("A");
    expect(session.opening).toBe(true);
    await open;
    seen.push(session.map?.info.path);
    answers["map.open"] = () => answered(mapAt("B"), changed(stateOf(2)));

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

  it("has nothing else begin until it is there, which would be done with that one", async () => {
    await session.open("A");
    const open = session.open("B");
    await Promise.all([session.save(), session.saveAs("C"), session.reload(), session.open("D")]);
    await Promise.all([session.askReload(), session.reloadAnyway()]);
    expect(session.question).toBeNull();
    await open;
    expect(session.map?.info.path).toBe("B");
    expect(core.names.filter((name) => /save|reload/i.test(name))).toEqual([]);
    expect(asked("map.open")).toHaveLength(2);
    // And no map is opened while one is saved.
    answers["map.save"] = () => answered({ written: [], removed: [], note: "" });
    const save = session.save();
    expect(session.busy).toBe(true);
    await session.open("D");
    expect(asked("map.open")).toHaveLength(2);
    expect(await save).toBe(true);
  });

  it("gives it another number, which it keeps when it is read again", async () => {
    answers["map.reload"] = () => answered(mapAt("A"), changed(stateOf(9)));
    await session.open("A");
    await session.reloadAnyway();
    expect(session.map?.id).toBe(1);
    await session.open("A");
    expect(session.map?.id).toBe(2);
  });

  it("sends what was typed meanwhile before the core is asked once more", async () => {
    await editA();
    answers["map.save"] = () =>
      answered({ written: ["a"], removed: [], note: "" }, changed(stateOf(7)));
    answers["map.undo"] = () => answered(true);
    const open = session.open("B");
    const { answer } = await question("unsaved");
    const { promise: drawn, resolve } = Promise.withResolvers<void>();
    beforeSave.mockReturnValue(drawn);
    answer("save");
    await vi.waitFor(() => expect(beforeSave).toHaveBeenCalled());
    const stop = typing(() => {
      stop();
      void part("map").undo();
    });
    resolve();
    await open;
    expect(core.names.slice(-3)).toEqual(["map.save", "map.undo", "map.open"]);
  });

  it("asks for one once, and for nothing else before that is answered", async () => {
    answers["map.ask"] = () => answered(null);
    const first = session.ask("archive");
    await Promise.all([
      session.ask("archive"),
      session.ask("folder"),
      session.saveAs(),
      session.open("A"),
    ]);
    await first;
    expect(core.names).toEqual(["map.ask"]);
    await session.ask("folder");
    expect(core.names).toEqual(["map.ask", "map.ask"]);
  });

  it("opens the one that was picked when a save began before the dialog was there", async () => {
    await session.open("A");
    answers["map.ask"] = () => answered("B");
    answers["map.save"] = () => answered({ written: [], removed: [], note: "" });
    await Promise.all([session.ask("archive"), session.save()]);
    expect(session.map?.info.path).toBe("B");
  });

  it("that cannot be opened says why, and leaves the open one", async () => {
    answers["map.open"] = () => refused("mapFile", "There is no map at X.");
    await session.open("X");
    expect(session.problem).toBe("There is no map at X.");
    expect(session.map).toBeNull();

    answers["map.open"] = ({ path }: { path: string }) =>
      path === "A" ? answered(mapAt("A"), changed(stateOf(1))) : refused("mapFile", "No.");
    await session.open("A");
    expect(session.problem).toBe("");
    await session.open("X");

    expect(session.map?.info.path).toBe("A");
    expect(said).toEqual([{ text: "No.", warn: true }]);
  });

  it("is told of once another is open, and not when that failed", async () => {
    await session.open("A");
    answers["map.open"] = () => refused("mapFile", "No.");
    await session.open("X");
    expect(opened).toEqual([true]);
  });

  it("asks the core's window for it, and opens nothing when the user picks none", async () => {
    answers["map.ask"] = ({ kind }: { kind: string }) =>
      answered(kind === "archive" ? "A.w3x" : null);
    await session.ask("folder");
    expect(asked("map.open")).toEqual([]);
    await session.ask("archive");
    expect(asked("map.open")).toEqual([{ path: "A.w3x", discard: false }]);
  });

  it("asks for its path where the core has no window", async () => {
    answers["map.ask"] = () => refused("noDialogs");
    await session.ask("folder");
    expect(session.question).toEqual({ about: "path" });
  });

  it("starts with the one the core has open, for a page loaded again", async () => {
    answers["map.current"] = () => answered({ map: mapAt("A"), state: stateOf(3, true) });
    await session.start();
    expect(session.map).toEqual({ id: 1, info: mapAt("A"), state: stateOf(3, true) });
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

  it("are saved and the map stays when that has something new to warn of, until it is left again", async () => {
    answers["map.save"] = () =>
      answered({ written: ["a"], removed: [], note: "Mind this." }, changed(stateOf(7)));
    const open = session.open("B");
    (await question("unsaved")).answer("save");
    await open;
    expect([session.map?.info.path, session.warnings]).toEqual(["A", ["Mind this."]]);

    await session.open("B");
    expect([session.map?.info.path, session.warnings]).toEqual(["B", []]);
  });

  it("are saved first when the user says so", async () => {
    answers["map.save"] = () =>
      answered({ written: ["war3map.w3u"], removed: [], note: "" }, changed(stateOf(7)));
    const open = session.open("B");
    (await question("unsaved")).answer("save");
    await open;

    expect(core.names.slice(-3)).toEqual(["map.open", "map.save", "map.open"]);
    expect(asked("map.open").at(-1)).toEqual({ path: "B", discard: false });
    expect(session.map?.info.path).toBe("B");
  });

  it("are saved once the subjects have done what they have to before it", async () => {
    let done = () => {};
    beforeSave.mockReturnValue(
      new Promise((resolve) => {
        done = resolve;
      }),
    );
    answers["map.save"] = () => answered({ written: [], removed: [], note: "" });
    const saved = session.save();
    await vi.waitFor(() => expect(beforeSave).toHaveBeenCalledOnce());
    expect([session.saving, asked("map.save")]).toEqual([true, []]);
    done();
    expect(await saved).toBe(true);
    expect(asked("map.save")).toHaveLength(1);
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

describe("with the questions off", () => {
  beforeEach(async () => {
    await editA();
    useFolder({ settings: '{"editor.confirm": false}' });
    answers["map.reload"] = () => answered(mapAt("A"), changed(stateOf(9)));
  });

  it("opening another map drops the edits and asks nothing", async () => {
    await session.open("B");
    expect(session.map?.info.path).toBe("B");
    expect(asked("map.open").at(-1)).toEqual({ path: "B", discard: true });
  });

  it("so does reading the map again, and closing the window", async () => {
    await session.askReload();
    expect(asked("map.reload")).toEqual([{ discard: true }]);
    expect(await session.mayClose()).toBe(true);
    expect(session.question).toBeNull();
  });
});

describe("reading the map again", () => {
  beforeEach(async () => {
    await editA();
    answers["map.reload"] = () => answered(mapAt("A"), changed(stateOf(9)));
  });

  it("is asked about, and then drops what is not saved", async () => {
    await session.askReload();
    expect(session.question).toEqual({ about: "reload" });
    expect(asked("map.reload")).toEqual([]);
    await session.reloadAnyway();
    expect(asked("map.reload")).toEqual([{ discard: true }]);
    expect(session.map?.state).toEqual(stateOf(9));
    expect(said.at(-1)?.text).toBe("Reloaded the map from disk");
  });

  it("is counted, as is opening one, but not when that failed: the map's own files may be others", async () => {
    const seen = [readings()];
    await session.reloadAnyway();
    seen.push(readings());
    await session.open("B");
    seen.push(readings());
    expect(new Set(seen).size).toBe(3);
    answers["map.reload"] = () => refused("mapFile", "No.");
    await session.reloadAnyway();
    expect(readings()).toBe(seen.at(-1));
  });

  // Else it would be set in the map read again, once its box goes.
  it("sends what is still in a box first, so it is dropped too", async () => {
    answers["map.undo"] = () => answered(true);
    const stop = typing(() => void part("map").undo());
    await session.reloadAnyway();
    stop();
    expect(core.names.slice(-2)).toEqual(["map.undo", "map.reload"]);
  });
});

describe("another game's data", () => {
  const told = (map: object | null) => ({ event: "map.otherGame", payload: { map } });

  it("comes with the map as the core has read it again", async () => {
    await session.open("A");
    const [before, opens] = [readings(), opened.length];
    const map = mapAt("A", { expansion: true });

    core.tell(told({ map, state: stateOf(9) }), changed(stateOf(9)));

    expect(session.map).toEqual({ id: 1, info: map, state: stateOf(9) });
    expect(readings()).not.toBe(before);
    expect(opened.length).toBe(opens);
    expect(said.at(-1)?.text).toBe("Read the map again with the data of the other Warcraft III");
    expect(session.question).toBeNull();
  });

  describe("while edits are not saved", () => {
    beforeEach(async () => {
      await editA();
      answers["map.save"] = () =>
        answered({ written: ["a"], removed: [], note: "" }, changed(stateOf(8)));
      answers["map.reload"] = ({ discard }: { discard: boolean }) =>
        discard || !session.map?.state.dirty
          ? answered(mapAt("A"), changed(stateOf(9)))
          : refused("unsaved");
      core.tell(told(null));
    });

    it("has them saved first when the user says so", async () => {
      const { answer, canSave, text } = await question("unsaved");
      expect(canSave).toBe(true);
      expect(text).toBe(
        "Save them before the map is read again with the data of the other Warcraft III?",
      );
      answer("save");
      await vi.waitFor(() => expect(session.map?.state).toEqual(stateOf(9)));
      expect(asked("map.save")).toHaveLength(1);
      expect(asked("map.reload")).toEqual([{ discard: false }, { discard: false }]);
    });

    it("waits when they are to stay, which is said", async () => {
      (await question("unsaved")).answer("cancel");
      await vi.waitFor(() => expect(said.at(-1)?.text).toMatch(/^The map still shows the data/));
      expect(session.map?.state.dirty).toBe(true);
      expect(asked("map.reload")).toEqual([{ discard: false }]);
    });
  });

  it("drops no edits by itself where nothing is asked", async () => {
    await editA();
    useFolder({ settings: '{"editor.confirm": false}' });
    core.tell(told(null));
    expect(said.at(-1)).toMatchObject({ warn: true });
    expect(said.at(-1)?.text).toMatch(/^The map still shows the data/);
    expect(asked("map.reload")).toEqual([]);
  });
});

it("closes no map whose edits the user wants to stay with", async () => {
  await editA();
  answers["map.current"] = () => answered({ map: mapAt("A"), state: stateOf(8, true) });
  const closes = session.close();
  (await question("unsaved")).answer("cancel");
  await closes;
  expect([asked("map.close"), session.map?.info.path]).toEqual([[], "A"]);
});

describe("closing the window", () => {
  beforeEach(editA);
  const isDirty = (dirty: boolean) => {
    answers["map.current"] = () => answered({ map: mapAt("A"), state: stateOf(8, dirty) });
  };

  it("is fine when nothing is unsaved, as the core says and not the page", async () => {
    isDirty(false);
    expect(await session.mayClose()).toBe(true);
    expect(session.question).toBeNull();
  });

  it("waits for what the user says of the edits", async () => {
    isDirty(true);
    const stays = session.mayClose();
    const asks = await question("unsaved");
    expect([asks.text, asks.canSave]).toEqual(["Save them before closing the window?", true]);
    asks.answer("cancel");
    expect(await stays).toBe(false);

    const drops = session.mayClose();
    (await question("unsaved")).answer("discard");
    expect(await drops).toBe(true);
  });

  it("does not happen when they could not be saved", async () => {
    isDirty(true);
    answers["map.save"] = () => refused("mapFile", "The disk is full.");
    const closes = session.mayClose();
    (await question("unsaved")).answer("save");
    expect(await closes).toBe(false);
  });

  it("does not happen while the save has something new to warn of, which nobody could read then", async () => {
    answers["map.save"] = () => {
      isDirty(false);
      return answered({ written: ["a"], removed: [], note: "Mind this." });
    };
    const closes = async () => {
      isDirty(true);
      const closing = session.mayClose();
      (await question("unsaved")).answer("save");
      return closing;
    };
    expect([await closes(), session.warnings]).toEqual([false, ["Mind this."]]);
    // It was there to read since.
    expect(await closes()).toBe(true);
  });

  it("asks again about an edit that came while the edits were saved", async () => {
    isDirty(true);
    answers["map.save"] = () => {
      isDirty(false);
      void part("map").undo();
      return answered({ written: ["a"], removed: [], note: "" });
    };
    answers["map.undo"] = () => {
      isDirty(true);
      return answered(true);
    };
    const closes = session.mayClose();
    const first = await question("unsaved");
    first.answer("save");
    await vi.waitFor(() => expect(session.question).not.toBe(first));
    (await question("unsaved")).answer("cancel");
    expect(await closes).toBe(false);
    expect(asked("map.save")).toHaveLength(1);
  });

  it("counts what is still in a box", async () => {
    isDirty(false);
    answers["map.undo"] = () => {
      isDirty(true);
      return answered(true);
    };
    const stop = typing(() => void part("map").undo());
    const closes = session.mayClose();
    (await question("unsaved")).answer("discard");
    stop();
    expect(await closes).toBe(true);
  });

  it("ends the question whose place a refused save takes", async () => {
    isDirty(true);
    const closes = session.mayClose();
    await question("unsaved");
    answers["map.save"] = () => refused("changedOnDisk", "The files changed.");
    await session.save();
    await question("changedOnDisk");
    expect(await closes).toBe(false);
  });

  describe("while a save runs", () => {
    let drawn = () => {};
    let saving: Promise<boolean>;
    beforeEach(() => {
      isDirty(true);
      beforeSave.mockReturnValue(
        new Promise((resolve) => {
          drawn = resolve;
        }),
      );
      saving = session.save();
    });
    const saves = (note = "") => {
      answers["map.save"] = () => {
        isDirty(false);
        return answered({ written: ["a"], removed: [], note });
      };
    };

    it("waits for that, and asks nothing when all is saved then", async () => {
      saves();
      const closes = session.mayClose();
      drawn();
      expect(await closes).toBe(true);
      expect(await saving).toBe(true);
      expect(session.question).toBeNull();
    });

    it("asks about an edit that came after it", async () => {
      answers["map.save"] = () =>
        answered({ written: ["a"], removed: [], note: "" }, changed(stateOf(9, true)));
      const closes = session.mayClose();
      drawn();
      (await question("unsaved")).answer("discard");
      expect(await closes).toBe(true);
    });

    it("does not happen when that fails or warns of something new, also with the questions off", async () => {
      useFolder({ settings: '{"editor.confirm": false}' });
      answers["map.save"] = () => refused("mapFile", "The disk is full.");
      let closes = session.mayClose();
      drawn();
      expect(await closes).toBe(false);
      expect(said.at(-1)?.text).toBe("Not saved: The disk is full.");

      saves("Mind this.");
      saving = session.save();
      closes = session.mayClose();
      drawn();
      expect(await closes).toBe(false);
    });
  });

  it("asks in place of a question that still waits, which is then cancelled", async () => {
    isDirty(true);
    const open = session.open("B");
    await question("unsaved");
    const closes = session.mayClose();
    await open;
    expect(session.map?.info.path).toBe("A");
    (await question("unsaved")).answer("discard");
    expect(await closes).toBe(true);
  });
});

describe("a save", () => {
  beforeEach(() => session.open("A"));

  it("says what it wrote", async () => {
    answers["map.save"] = () =>
      answered({
        written: ["war3map.w3u", "war3map.wts"],
        removed: [],
        note: "",
      });

    expect(await session.save()).toBe(true);

    expect(said).toEqual([
      {
        text: "Saved 2 files",
        more: "war3map.w3u\nwar3map.wts",
      },
    ]);
  });

  it("keeps what the core warns of until another writes something and has less to warn of", async () => {
    const saves = async (written: string[], note: string) => {
      answers["map.save"] = () => answered({ written, removed: [], note });
      await session.save();
      return session.warnings;
    };
    const first = await saves(["a"], "Mind this.\nAnd this.");
    expect(first).toEqual(["Mind this.", "And this."]);
    // The very list, so it stays closed once the user closed it.
    expect(await saves(["a"], "Mind this.\nAnd this.")).toBe(first);
    expect(await saves([], "")).toBe(first);
    expect(await saves(["a"], "And this.")).toEqual(["And this."]);
    expect(await saves(["a"], "")).toEqual([]);

    const [saved, nothing] = ["Saved 1 file", "Nothing to save"];
    expect(said.map(({ text }) => text)).toEqual([saved, saved, nothing, saved, saved]);
  });

  it("has nothing more to warn of once another map is open", async () => {
    answers["map.save"] = () => answered({ written: ["a"], removed: [], note: "Mind this." });
    await session.save();
    await session.open("B");
    expect(session.warnings).toEqual([]);
  });

  it("does not start while another runs", async () => {
    answers["map.save"] = () => answered({ written: [], removed: [], note: "" });
    const first = session.save();
    expect(await session.save()).toBe(false);
    expect(await first).toBe(true);
    expect(asked("map.save")).toHaveLength(1);
  });

  it("runs once more when that was asked for while it ran and something was edited since", async () => {
    let dirty = true;
    answers["map.current"] = () => answered({ map: mapAt("A"), state: stateOf(3, dirty) });
    answers["map.save"] = () => answered({ written: ["a"], removed: [], note: "" });
    answers["map.undo"] = () => answered(true);
    const first = session.save();
    const box = vi.fn(() => void part("map").undo());
    const stop = typing(box);
    await Promise.all([session.save(), session.save()]);
    stop();
    // What was typed by then belongs to it.
    expect(box).toHaveBeenCalledTimes(2);
    expect(await first).toBe(true);
    expect(asked("map.save")).toHaveLength(2);
    expect(session.saving).toBe(false);

    dirty = false;
    await Promise.all([session.save(), session.save()]);
    expect(asked("map.save")).toHaveLength(3);
  });

  it("says what it took out of the map, also when it wrote nothing", async () => {
    const saves = async (written: string[], removed: string[]) => {
      answers["map.save"] = () => answered({ written, removed, note: "" });
      await session.save();
      return said.at(-1);
    };
    expect(await saves([], ["README.txt"])).toEqual({
      text: "Took 1 file out of the map",
      more: "README.txt (taken out)",
    });
    expect(await saves(["war3map.imp"], ["a.txt", "b.txt"])).toEqual({
      text: "Saved 1 file, took out 2",
      more: "war3map.imp\na.txt (taken out)\nb.txt (taken out)",
    });
  });

  it("that only took a file out has no warning of an earlier one any more", async () => {
    answers["map.save"] = () => answered({ written: ["a"], removed: [], note: "Mind this." });
    await session.save();
    answers["map.save"] = () => answered({ written: [], removed: ["b"], note: "" });
    await session.save();
    expect(session.warnings).toEqual([]);
  });

  it("comes after what is still in a box", async () => {
    answers["map.save"] = () => answered({ written: [], removed: [], note: "" });
    answers["map.undo"] = () => answered(true);
    const stop = typing(() => void part("map").undo());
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
      return answered(mapAt("A"), changed(stateOf(9)));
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

describe("saving the map as another one", () => {
  const saved = (note = "") => answered({ map: mapAt("B"), note }, changed(stateOf(9)));

  it("goes on with that one, and says what the save warned of", async () => {
    await editA();
    answers["map.saveAs"] = () => saved("The script is behind.");
    await session.saveAs();
    expect(asked("map.saveAs")).toEqual([{ path: null }]);
    // To the user it is the same map still.
    expect(session.map).toEqual({ id: 1, info: mapAt("B"), state: stateOf(9) });
    expect(session.warnings).toEqual(["The script is behind."]);
    expect(said).toEqual([{ text: "Saved as B" }]);
    expect(opened).toEqual([true, false]);
    expect([session.saving, session.opening]).toEqual([false, false]);
  });

  it("changes nothing when the user gives no place, or it cannot be written", async () => {
    await editA();
    const before = session.map;
    answers["map.saveAs"] = () => answered(null);
    await session.saveAs();
    expect(said).toEqual([]);
    answers["map.saveAs"] = () => refused("mapFile", "The disk is full.");
    await session.saveAs();
    expect(said).toEqual([{ text: "Not saved: The disk is full.", warn: true }]);
    answers["map.saveAs"] = () => refused("changedOnDisk", "It changed.");
    await session.saveAs();
    expect(session.question).toEqual({ about: "changedOnDisk", text: "It changed." });
    expect(session.map).toEqual(before);
    expect(opened).toEqual([true]);
  });

  it("asks for the place where the core has no window", async () => {
    await session.open("A");
    answers["map.saveAs"] = ({ path }: { path: string | null }) =>
      path === null ? refused("noDialogs") : saved();
    await session.saveAs();
    expect(session.question).toEqual({ about: "saveAs" });
    await session.saveAs("B");
    expect(session.map?.info.path).toBe("B");
  });
});

describe("undo and redo", () => {
  it("send what is still in a box first, so that is what goes", async () => {
    for (const step of ["undo", "redo"] as const) {
      const box = vi.fn();
      const stop = typing(box);
      const done = session[step]();
      expect(box, step).toHaveBeenCalledOnce();
      stop();
      await done;
    }
  });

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
