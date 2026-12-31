import { beforeEach, describe, expect, it, vi } from "vitest";
import {
  address,
  bytes,
  connect,
  errorText,
  isRefusal,
  on,
  onLost,
  onWaiting,
  part,
  read,
  tell,
} from "./bridge.ts";
import { readGameFile } from "./gameFiles.ts";
import { answered, FakeCore, refused } from "./testing.ts";

const map = part("map");
const objects = part("objects");

/** Connects to a core that answers nothing by itself, and gives what the page sent and a way to answer. */
function silent() {
  const sent: { id: number; command: string; args: unknown }[] = [];
  let receive: (text: string) => void = () => {};
  connect({
    files: "http://core",
    read: async () => null,
    send: (text) => sent.push(JSON.parse(text)),
    listen: (listener) => {
      receive = listener;
    },
  });
  return { sent, reply: (message: object) => receive(JSON.stringify(message)) };
}

describe("a message", () => {
  it("is named by its subject, and gives the core's answer", async () => {
    const core = new FakeCore(() => answered([]));
    connect(core);

    await expect(objects.tree({ kind: "unit" })).resolves.toEqual([]);
    await map.undo();

    expect(core.asked).toEqual([
      { command: "objects.tree", args: { kind: "unit" } },
      { command: "map.undo", args: {} },
    ]);
  });

  it("gets its own answer, whatever order they come in", async () => {
    const core = silent();
    const first = map.undo();
    const second = map.redo();
    const [undo, redo] = core.sent;

    core.reply({ id: redo?.id, ok: true, result: false });
    core.reply({ id: undo?.id, ok: true, result: true });

    await expect(first).resolves.toBe(true);
    await expect(second).resolves.toBe(false);
  });

  it("is on its way to the core before anyone hears that the page waits", () => {
    const core = silent();
    const sent: number[] = [];
    onWaiting(() => sent.push(core.sent.length));
    void map.undo();
    expect(sent).toEqual([1]);
  });

  it("takes no answer meant for the page before, when the page was loaded again", async () => {
    const before = silent();
    void map.undo();
    const after = silent();
    void map.undo();

    expect(after.sent[0]?.id).not.toBe(before.sent[0]?.id);
  });

  it("that is refused throws why, by code and in words", async () => {
    connect(new FakeCore(() => refused("changedOnDisk", "It changed.")));

    const error = await map.save().catch((caught: unknown) => caught);

    expect(isRefusal(error, "changedOnDisk")).toBe(true);
    expect(isRefusal(error, "unsaved")).toBe(false);
    expect(errorText(error)).toBe("It changed.");
  });

  it("is checked when the page is built", async () => {
    connect(new FakeCore(() => answered()));

    // @ts-expect-error: there is no such kind.
    await objects.tree({ kind: "dragon" });
    // @ts-expect-error: the tree needs its kind.
    await objects.tree();
    // @ts-expect-error: there is no such message.
    await objects.dance?.();
  });

  it("the core could not read fails all that wait, as it cannot say which it was", async () => {
    const core = silent();
    const first = map.undo();
    const second = map.redo();

    core.reply({ id: null, ok: false, error: { code: "badRequest", message: "Not JSON." } });

    await expect(first).rejects.toThrow("Not JSON.");
    await expect(second).rejects.toThrow("Not JSON.");
    const third = map.undo();
    core.reply({ id: core.sent[2]?.id, ok: true, result: true });
    await expect(third).resolves.toBe(true);
  });
});

describe("what the core is told", () => {
  const typed = { id: 1, text: "dir" };

  it("waits for no answer", () => {
    const { sent } = silent();
    const waits: boolean[] = [];
    onWaiting((waiting) => waits.push(waiting));

    tell("terminal", "write", typed);

    expect(sent).toEqual([{ command: "terminal.write", args: typed }]);
    expect(waits).toEqual([]);
  });

  it("goes nowhere once the connection is lost", () => {
    const core = new FakeCore(() => undefined);
    connect(core);
    core.lose();

    tell("terminal", "write", typed);

    expect(core.asked).toEqual([]);
  });
});

describe("what the core tells", () => {
  it("goes to those who listen to it, until they stop", () => {
    const core = new FakeCore(() => undefined);
    connect(core);
    const heard: boolean[] = [];
    const state = {
      dirty: true,
      canUndo: true,
      canRedo: false,
      title: null,
      options: null,
      parts: {},
    };

    const stop = on("map", "changed", ({ dirty }) => heard.push(dirty));
    core.tell({ event: "map.changed", payload: state });
    core.tell({ event: "gameData.changed", payload: {} });
    stop();
    core.tell({ event: "map.changed", payload: state });

    expect(heard).toEqual([true]);
  });
});

describe("a lost connection", () => {
  let core: FakeCore;
  beforeEach(() => {
    core = new FakeCore(() => answered());
    connect(core);
  });

  it("fails what waits and all that comes after, and says so once", async () => {
    let told = 0;
    onLost(() => told++);
    const waiting = map.undo();

    core.lose();

    await expect(waiting).rejects.toThrow(/lost/);
    await expect(map.redo()).rejects.toThrow(/lost/);
    expect(core.names).toEqual(["map.undo"]);
    expect(told).toBe(1);
  });
});

describe("a file", () => {
  const icon = { file: "/assets/icon", query: "?path=a.blp", type: "", bytes: "AQID" };

  it("is what is made of its bytes, or a copy of them", async () => {
    connect(new FakeCore(() => undefined, [icon]));

    const args = { path: "a.blp" };
    expect(await read("assets", "icon", args, (bytes) => bytes.length)).toBe(3);
    expect(new Uint8Array(await bytes("assets", "icon", args))).toEqual(new Uint8Array([1, 2, 3]));
  });

  it("that the core does not have is none, and an error where it must be there", async () => {
    connect(new FakeCore(() => undefined));

    expect(await read("assets", "icon", { path: "b.blp" }, () => 1)).toBeNull();
    await expect(bytes("assets", "icon", { path: "b.blp" })).rejects.toThrow("assets/icon");
  });

  it("is asked for as a mode and a tileset have it, a short one first and the whole of it last", async () => {
    const core = new FakeCore(() => undefined);
    const reads = vi.spyOn(core, "read");
    connect(core);
    const { signal } = new AbortController();

    const use = () => 1;
    await readGameFile("A b.dds", { mode: "de", tileset: "L" }, use, { side: 256, signal });
    await readGameFile("A b.dds", { mode: "de", tileset: "L" }, use, { later: true });
    await readGameFile("A.mdx", { mode: "sd", tileset: null }, use);

    expect(reads.mock.calls.map(([address, , when]) => [address, when])).toEqual([
      ["/assets/file?path=A+b.dds&mode=de&tileset=L&side=256", { signal, turn: "first" }],
      ["/assets/file?path=A+b.dds&mode=de&tileset=L", { signal: undefined, turn: "later" }],
      ["/assets/file?path=A.mdx&mode=sd", { signal: undefined, turn: undefined }],
    ]);
  });
});

describe("a file's address", () => {
  it("starts at the connection's, with the arguments as its query", () => {
    connect(new FakeCore(() => undefined));

    const icon = new URL(address("assets", "icon", { path: "Units\\A b&c.blp", mode: "sd" }));

    expect(icon.origin + icon.pathname).toBe("http://core/assets/icon");
    expect([...icon.searchParams]).toEqual([
      ["path", "Units\\A b&c.blp"],
      ["mode", "sd"],
    ]);
  });
});
