// @vitest-environment jsdom
import { flushSync } from "svelte";
import { afterEach, beforeEach, describe, expect, it } from "vitest";
import type { OpenMap } from "../controls/index.ts";
import { connect, lastSent, part } from "./bridge.ts";
import { FromMap } from "./fromMap.svelte.ts";
import { answered, FakeCore, idOf, mapAt } from "./testing.ts";

type Args = { id: string };

let map = $state.raw<OpenMap | null>(null);
let asked: string[] = [];
let answers: ((text: string) => void)[] = [];
let refusals: ((error: Error) => void)[] = [];
let shown: (string | null)[] = [];
let texts: FromMap<Args, string>;
let stop = () => {};

const open = (name: string, version: number): OpenMap => ({
  id: idOf(name),
  info: mapAt(name),
  state: at(version),
});
const at = (version: number) => ({
  dirty: false,
  canUndo: false,
  canRedo: false,
  title: null,
  options: null,
  parts: { objects: { version, changes: 0 } },
});
/** Lets what was asked for be asked, and what was answered be shown. */
async function settle(): Promise<void> {
  flushSync();
  await new Promise((resolve) => setTimeout(resolve));
  flushSync();
}
function changeTo(version: number): void {
  if (map) map = { ...map, state: at(version) };
}

beforeEach(() => {
  map = open("A", 1);
  asked = [];
  answers = [];
  refusals = [];
  shown = [];
  const shell = {
    get map() {
      return map;
    },
  };
  texts = new FromMap<Args, string>(shell, ["objects"], ({ id }) => {
    asked.push(id);
    return new Promise((resolve, reject) => {
      answers.push(resolve);
      refusals.push(reject);
    });
  });
  stop = $effect.root(() => {
    const text = $derived(texts.get({ id: "hfoo" }));
    $effect(() => {
      shown.push(text);
    });
  });
});
afterEach(() => stop());

describe("an answer from the map", () => {
  it("is asked for once something shows it, and once only", async () => {
    await settle();
    expect(texts.get({ id: "hfoo" })).toBeNull();
    answers[0]?.("one");
    await settle();
    expect(texts.get({ id: "hfoo" })).toBe("one");

    await settle();
    expect(asked).toEqual(["hfoo"]);
    expect(shown).toEqual([null, "one"]);
  });

  it("is the map's as it is now until its part has another version", async () => {
    await settle();
    expect(texts.now({ id: "hfoo" })).toBeNull();
    answers[0]?.("one");
    await settle();
    expect(texts.now({ id: "hfoo" })).toBe("one");
    changeTo(2);
    expect([texts.now({ id: "hfoo" }), texts.get({ id: "hfoo" })]).toEqual([null, "one"]);
    await settle();
    // The same answer again is the new one all the same.
    answers[1]?.("one");
    await settle();
    expect(texts.now({ id: "hfoo" })).toBe("one");
  });

  it("is asked for again when its part has another version, and shows until the new one is there", async () => {
    await settle();
    answers[0]?.("one");
    await settle();

    changeTo(2);
    await settle();
    expect(asked).toEqual(["hfoo", "hfoo"]);
    expect(shown).toEqual([null, "one"]);
    answers[1]?.("two");
    await settle();

    expect(shown).toEqual([null, "one", "two"]);
  });

  it("that is old when it comes is shown, and the newest asked for", async () => {
    await settle();
    changeTo(2);
    changeTo(3);
    await settle();
    expect(asked).toHaveLength(2);

    answers[0]?.("one");
    answers[1]?.("three");
    await settle();

    expect(shown.at(-1)).toBe("three");
    expect(asked).toHaveLength(2);
  });

  it("that comes after the one to a later question is not kept", async () => {
    await settle();
    changeTo(2);
    await settle();
    answers[1]?.("two");
    await settle();
    answers[0]?.("one");
    await settle();
    expect(shown).toEqual([null, "two"]);
    expect(texts.now({ id: "hfoo" })).toBe("two");
  });

  it("that is as it was is the one for the map now, also for what follows that", async () => {
    const now: (string | null)[] = [];
    const end = $effect.root(() => {
      $effect(() => {
        now.push(texts.now({ id: "hfoo" }));
      });
    });
    await settle();
    answers[0]?.("one");
    await settle();
    changeTo(2);
    await settle();
    answers[1]?.("one");
    await settle();
    expect(now).toEqual([null, "one", null, "one"]);
    expect(shown).toEqual([null, "one"]);
    end();
  });

  it("that is as it was is not drawn anew, nor asked for again", async () => {
    await settle();
    answers[0]?.("one");
    await settle();
    for (const version of [2, 3]) {
      changeTo(version);
      await settle();
      answers[version - 1]?.("one");
      await settle();
    }
    expect(texts.get({ id: "hfoo" })).toBe("one");
    await settle();
    expect(asked).toHaveLength(3);
    expect(shown).toEqual([null, "one"]);
  });

  it("does not show in another map, even at the same version", async () => {
    await settle();
    answers[0]?.("one");
    await settle();

    map = open("B", 1);
    await settle();

    expect(shown.at(-1)).toBeNull();
    expect(asked).toHaveLength(2);
  });

  it("is no answer when the core refuses, and says why until it does not", async () => {
    await settle();
    refusals[0]?.(new Error("There is no hfoo."));
    await settle();
    expect(texts.get({ id: "hfoo" })).toBeNull();
    expect(texts.problem({ id: "hfoo" })).toBe("There is no hfoo.");

    changeTo(2);
    await settle();
    answers[1]?.("back");
    await settle();

    expect(texts.problem({ id: "hfoo" })).toBe("");
    expect(shown.at(-1)).toBe("back");
  });

  it("knows of what the page had sent before it was asked for, also when it is as it was", async () => {
    connect(new FakeCore(() => answered()));
    await settle();
    answers[0]?.("one");
    await settle();
    void part("map").undo();
    const sent = lastSent();
    let seen = true;
    const end = $effect.root(() => {
      $effect(() => {
        seen = texts.isAfter({ id: "hfoo" }, sent);
      });
    });
    changeTo(2);
    await settle();
    expect(seen).toBe(false);
    answers[1]?.("one");
    await settle();
    expect(seen).toBe(true);
    end();
  });

  it("that was let go of is not there until it is asked for anew", async () => {
    await settle();
    answers[0]?.("one");
    await settle();
    texts.forget({ id: "hfoo" });
    expect(texts.get({ id: "hfoo" })).toBeNull();
    await settle();
    answers[1]?.("two");
    await settle();
    expect(texts.get({ id: "hfoo" })).toBe("two");
  });

  it("can be waited for until it is the one for the map as it is", async () => {
    await settle();
    answers[0]?.("one");
    await settle();
    let caughtUp = false;

    changeTo(2);
    void texts.caughtUp({ id: "hfoo" }).then(() => {
      caughtUp = true;
    });
    await settle();
    expect(caughtUp).toBe(false);
    answers[1]?.("two");
    await settle();

    expect(caughtUp).toBe(true);
    await texts.caughtUp({ id: "hfoo" });
    expect(asked).toHaveLength(2);
  });

  it("is nothing with no map open", async () => {
    map = null;
    await settle();

    expect(texts.get({ id: "hkni" })).toBeNull();
    expect(texts.problem({ id: "hkni" })).toBe("");
    expect(asked).not.toContain("hkni");
  });

  it("is kept when it was looked at again after many others", async () => {
    const look = async (id: string) => {
      texts.get({ id });
      await Promise.resolve();
      answers.at(-1)?.(id);
      await settle();
    };
    await settle();
    answers[0]?.("one");
    await settle();
    for (let number = 1; number <= 31; number++) await look(`h${number}`);
    texts.get({ id: "hfoo" });
    await look("a1");
    expect(shown).toEqual([null, "one"]);
  });

  it("is kept for the last ones looked at only", async () => {
    stop();
    asked = [];
    for (let number = 0; number < 40; number++) {
      texts.get({ id: `h${number}` });
      await Promise.resolve();
      answers.at(-1)?.(`${number}`);
    }
    await settle();

    expect(texts.get({ id: "h39" })).toBe("39");
    expect(asked).toHaveLength(40);
    expect(texts.get({ id: "h1" })).toBeNull();
    await settle();
    expect(asked.at(-1)).toBe("h1");
  });
});
