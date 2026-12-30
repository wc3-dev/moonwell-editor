// @vitest-environment jsdom
import { beforeEach, describe, expect, it } from "vitest";
import { connect, toBytes } from "../bridge/index.ts";
import { answered, FakeCore } from "../bridge/testing.ts";
import { dropped } from "./dropped.ts";

type Entry = { name: string; isFile: boolean; isDirectory: boolean };

const fileEntry = (name: string, bytes: Uint8Array<ArrayBuffer> = new Uint8Array([1])) => ({
  name,
  isFile: true,
  isDirectory: false,
  file: (done: (file: File) => void) => done(new File([bytes], name)),
});

/** A folder as the browser gives it: some of what is in it at a time. */
const folderEntry = (name: string, ...inside: Entry[]) => ({
  name,
  isFile: false,
  isDirectory: true,
  createReader: () => {
    const left = [...inside];
    return { readEntries: (done: (some: Entry[]) => void) => done(left.splice(0, 2)) };
  },
});

const data = (...entries: Entry[]) =>
  ({
    items: entries.map((entry) => ({ kind: "file", webkitGetAsEntry: () => entry })),
  }) as unknown as DataTransfer;

let core: FakeCore;
beforeEach(() => {
  let number = 0;
  core = new FakeCore(({ args }) =>
    answered((args as { upload: number | null }).upload ?? ++number),
  );
  connect(core);
});

describe("what is dropped", () => {
  it("is every file, with a folder's name and folders kept, but none that starts with a dot", async () => {
    const found = await dropped(
      data(
        fileEntry("a.blp"),
        folderEntry(
          "Icons",
          fileEntry("b.blp"),
          fileEntry(".hidden"),
          folderEntry("Deep", fileEntry("c.blp")),
          fileEntry("d.blp"),
        ),
      ),
      "war3mapImported",
    );
    expect(found.map(({ path }) => path)).toEqual([
      "war3mapImported\\a.blp",
      "war3mapImported\\Icons\\b.blp",
      "war3mapImported\\Icons\\Deep\\c.blp",
      "war3mapImported\\Icons\\d.blp",
    ]);
  });

  it("can be a file that is nowhere on the computer", async () => {
    const item = {
      kind: "file",
      webkitGetAsEntry: () => null,
      getAsFile: () => new File(["a"], "a.png"),
    };
    const items = [{ kind: "string" }, item];
    const [file] = await dropped({ items } as unknown as DataTransfer, "Icons");
    expect([file?.path, await file?.read()]).toEqual(["Icons\\a.png", { upload: 1 }]);
  });

  it("goes to its own place when the folder has one in a map", async () => {
    const mode = folderEntry("_hd.w3mod", fileEntry("a.blp"));
    const found = await dropped(data(mode), "war3mapImported");
    expect(found.map(({ path }) => path)).toEqual(["_hd.w3mod\\a.blp"]);
  });

  it("is handed to the core in pieces when it is large", async () => {
    const bytes = new Uint8Array(3 * 2 ** 20 + 2).fill(7);
    const [large, empty] = await dropped(
      data(fileEntry("large.mdx", bytes), fileEntry("empty.txt", new Uint8Array())),
      "",
    );
    expect(await large?.read()).toEqual({ upload: 1 });
    expect(await empty?.read()).toEqual({ upload: 2 });
    const sent = core.asked.map(({ args }) => args as { bytes: string; upload: number | null });
    expect(sent.map(({ bytes, upload }) => [toBytes(bytes).byteLength, upload])).toEqual([
      [3 * 2 ** 20, null],
      [2, 1],
      [0, null],
    ]);
  });
});
