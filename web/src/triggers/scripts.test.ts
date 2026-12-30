// @vitest-environment jsdom
/** The scripts on the stage of the trigger page, which the script editor shows too. */
import { cleanup, fireEvent, waitFor } from "@testing-library/svelte";
import { afterEach, describe, expect, it } from "vitest";
import { sendTyped } from "../controls/index.ts";
import { showPage } from "../controls/testing.ts";
import type { FakeTriggers } from "../scripts/testing.ts";
import { aMoment, onStage, rowOf, scriptWith, showTriggers, typesIn } from "./testing.ts";

afterEach(cleanup);

/** The page with a trigger that is text on the stage. */
async function showSpell() {
  const page = await showTriggers();
  await fireEvent.click(await rowOf("Spell"));
  await onStage("Spell");
  return page;
}

/** The core is at a save: what it is sent waits until the function that this gives is called. */
function atSave({ core }: FakeTriggers): () => void {
  const send = core.send;
  const waiting: string[] = [];
  core.send = (text) => void waiting.push(text);
  return () => {
    core.send = send;
    for (const text of waiting) core.send(text);
  };
}

it("shows what an undo made of a script, also when more was typed while a save was on its way", async () => {
  const { map } = await showTriggers();
  const script = await scriptWith("// head");
  await typesIn(script, "a// head");
  // The save asks for what is typed.
  sendTyped();
  await typesIn(script, "ab// head");
  map.change({ headerCode: "a// head" });
  await aMoment();
  expect(script.value).toBe("ab// head");
  await fireEvent.blur(script);
  map.change({ headerCode: "ab// head" });
  await aMoment();
  map.change({ headerCode: "a// head" });
  await scriptWith("a// head");
});

it("leaves the keys to the tree, whose rows the user goes through", async () => {
  const { code } = await showSpell();
  await scriptWith("// spell");
  await fireEvent.click(await rowOf("Map Script"));
  await scriptWith("// head");
  expect(new Set(code.attached)).toEqual(new Set([false]));
});

it("sends what was typed in one before another one shows", async () => {
  const { map } = await showSpell();
  await typesIn(await scriptWith("// spell"), "// typed");
  await fireEvent.click(await rowOf("Map Script"));
  await scriptWith("// head");
  expect(map.asked("setCode")).toEqual([{ id: 3, code: "// typed" }]);
  expect(map.asked("setHeader")).toEqual([]);
});

describe("a script that is open in the script editor too", () => {
  it("shows what was just typed on the stage there, also while the core is at a save", async () => {
    const { map, scripts } = await showSpell();
    scripts.open(3);
    await waitFor(() => expect(scripts.text).toBe("// Spell"));
    const script = await scriptWith("// spell");
    const goOn = atSave(map);
    await typesIn(script, "// spell typed");
    await fireEvent.blur(script);
    await aMoment();
    expect(scripts.text).toBe("// spell typed");
    goOn();
    await waitFor(() => expect(map.asked("setCode")).toEqual([{ id: 3, code: "// spell typed" }]));
  });

  it("shows what was typed there on the stage, also while the core is at a save", async () => {
    const { map, scripts } = await showSpell();
    scripts.open(3);
    const goOn = atSave(map);
    void scripts.send(3, "// spell and more");
    await scriptWith("// spell and more");
    goOn();
  });

  it("shows it also when the core had it before the save, and the page was not there", async () => {
    const { map, scripts, subject } = await showSpell();
    scripts.open(3);
    cleanup();
    void scripts.send(3, "// spell and more");
    await aMoment();
    const goOn = atSave(map);
    showPage(subject.page);
    await onStage("Spell");
    await scriptWith("// spell and more");
    goOn();
  });

  it("does so for the map's own script", async () => {
    const { map, scripts } = await showTriggers();
    scripts.open(0);
    const goOn = atSave(map);
    void scripts.send(0, "// there");
    const script = await scriptWith("// there");
    await typesIn(script, "// here\n// there");
    await fireEvent.blur(script);
    expect(scripts.text).toBe("// here\n// there");
    goOn();
    await waitFor(() =>
      expect(map.asked("setHeader")).toEqual([{ code: "// there" }, { code: "// here\n// there" }]),
    );
  });

  it("is one document for Monaco, wherever it shows", async () => {
    const { code, scripts } = await showSpell();
    await scriptWith("// spell");
    scripts.open(3);
    await waitFor(() => expect(scripts.script).not.toBeNull());
    const { of, id, map } = scripts.script ?? {};
    expect(code.shown.at(-1)).toMatchObject({ of, id, map });
  });
});
