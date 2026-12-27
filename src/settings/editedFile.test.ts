import { beforeEach, describe, expect, test } from "vitest";
import { connect } from "../bridge/index.ts";
import { answered, FakeCore, refused } from "../bridge/testing.ts";
import { EditedFile } from "./editedFile.svelte.ts";
import { folderProblem, forgetProblems } from "./folder.ts";

let core: FakeCore;
let refuses: boolean;
let file: EditedFile;

beforeEach(() => {
  refuses = false;
  core = new FakeCore(() => (refuses ? refused("settingsFile", "Disk full") : answered()));
  connect(core);
  forgetProblems();
  file = new EditedFile("settings.json");
});

/** The texts the page wrote. */
const written = () => core.asked.map(({ args }) => (args as { text: string }).text);

describe("taking a text", () => {
  test("a file that is not there holds nothing", () => {
    file.take(null);
    expect(file.values).toEqual({});
    expect(file.broken).toBeNull();
  });

  test("a text that reads is its keys, and says which line each is on", () => {
    file.take('{\n  // mine\n  "a": 1\n}');
    expect(file.values).toEqual({ a: 1 });
    expect(file.lineOf("a")).toBe(3);
    expect(file.lineOf("b")).toBeUndefined();
  });

  test("a file with nothing in it holds nothing, and is no mistake", () => {
    file.take("// soon\n");
    expect(file.values).toEqual({});
    expect(file.broken).toBeNull();
  });

  test("a text that is not JSON says why, and leaves what there was", () => {
    file.take('{"a": 1}');
    file.take('{\n  "a": \n');
    expect(file.broken).toEqual({ code: "notJson", line: 3 });
    expect(file.values).toEqual({ a: 1 });
    file.take('{"a": 2}');
    expect(file.broken).toBeNull();
    expect(file.values).toEqual({ a: 2 });
  });

  test("JSON that is not an object is a mistake too", () => {
    file.take("[1]");
    expect(file.broken).toEqual({ code: "notJson", line: 1 });
  });

  test("a file the core could not read says so", () => {
    file.take(null, true);
    expect(file.broken).toEqual({ code: "unreadable" });
  });
});

describe("changing the file", () => {
  test("with no file, the first change makes one under its schema", () => {
    file.take(null);
    file.change({ a: 1 });
    expect(core.asked).toEqual([
      {
        command: "settings.write",
        args: {
          file: "settings.json",
          text: '{\n  "$schema": "./schemas/settings.schema.json",\n  "a": 1\n}\n',
        },
      },
    ]);
    expect(file.values).toEqual({ a: 1 });
  });

  test("builds on the latest text, the file's own or the last write", () => {
    file.take('{"a": 1}');
    file.change({ b: 2 });
    file.change({ a: undefined });
    expect(written()).toEqual(['{"a": 1, "b": 2}', '{"b": 2}']);
    expect(file.values).toEqual({ b: 2 });
  });

  test("several keys are one write", () => {
    file.take('{"a": 1, "b": 2}');
    file.change({ a: undefined, b: 3, c: 4 });
    expect(written()).toEqual(['{"b": 3, "c": 4}']);
  });

  test("one that leaves the text as it is writes nothing", () => {
    file.take('{"a": 1}');
    file.change({ a: 1, b: undefined });
    file.take(null);
    file.change({ a: undefined });
    expect(written()).toEqual([]);
  });

  test("is not written to a file that cannot be read, but lasts until one comes that can", () => {
    file.take('{"a": 1}');
    file.take("{ oops");
    file.change({ b: 2 });
    expect(file.values).toEqual({ a: 1, b: 2 });
    expect(written()).toEqual([]);

    file.take('{"a": 3}');
    expect(file.values).toEqual({ a: 3 });
    file.change({ b: 2 });
    expect(written()).toEqual(['{"a": 3, "b": 2}']);
  });

  test("nor to one the core could not read, until its text comes", () => {
    file.take('{"b": 1}');
    file.take(null, true);
    file.change({ a: 1 });
    file.change({ a: 2, b: undefined });
    file.take(null, true);
    expect(file.values).toEqual({ a: 2 });
    expect(written()).toEqual([]);
    file.take('{"b": 1, "c": 3}');
    expect(file.values).toEqual({ a: 2, c: 3 });
    expect(written()).toEqual(['{"c": 3, "a": 2}']);
    file.take('{"c": 4}');
    expect(file.values).toEqual({ c: 4 });
  });

  test("that the core refuses is in the next write too, and says so", async () => {
    refuses = true;
    file.take("{}");
    file.change({ a: 1 });
    await expect.poll(folderProblem).toContain("Disk full");
    file.change({ b: 2 });
    expect(JSON.parse(written().at(-1) ?? "")).toEqual({ a: 1, b: 2 });
  });
});

describe("the page's own write that comes back", () => {
  test("changes nothing", () => {
    file.take("{}");
    file.change({ a: 1 });
    file.change({ a: 2 });
    const [first, second] = written() as [string, string];

    // Late, after a newer write: the newer one stays, and the next change builds on it.
    file.take(first);
    expect(file.values).toEqual({ a: 2 });
    file.change({ b: 3 });
    expect(JSON.parse(written().at(-1) ?? "")).toEqual({ a: 2, b: 3 });
    file.take(second);
    expect(file.values).toEqual({ a: 2, b: 3 });
  });

  test("stands for the writes before it when it comes first", () => {
    file.take("{}");
    for (const a of [1, 2, 3]) file.change({ a });
    const [first, second, third] = written() as [string, string, string];
    file.take(second);
    file.take(third);
    expect(file.values).toEqual({ a: 3 });
    // Nothing of the page's is on its way any more, so this one is somebody else's.
    file.take(first);
    expect(file.values).toEqual({ a: 1 });
  });

  test("comes as often as it was written", () => {
    file.take("{}");
    for (const a of [1, 2, 1]) file.change({ a });
    const [one, two] = written() as [string, string];
    for (const text of [one, two, one]) file.take(text);
    file.change({ a: 5 });
    file.take(one);
    expect(file.values).toEqual({ a: 1 });
  });

  test("stands for every write before it when only the last of a few comes back", () => {
    file.take("{}");
    for (const a of [1, 2, 1]) file.change({ a });
    const [, two, last] = written() as [string, string, string];
    file.take(last);
    // Nothing of the page's is on its way any more, so this one is somebody else's.
    file.take(two);
    expect(file.values).toEqual({ a: 2 });
  });

  test("is somebody else's after a text from outside", () => {
    file.take("{}");
    file.change({ a: 1 });
    const [ours] = written() as [string];
    file.take('{"a": 9}');
    expect(file.values).toEqual({ a: 9 });
    file.take(ours);
    expect(file.values).toEqual({ a: 1 });
  });

  test("is not a file that is gone", () => {
    file.take("{}");
    file.change({ a: 1 });
    file.take(null);
    expect(file.values).toEqual({});
  });
});
