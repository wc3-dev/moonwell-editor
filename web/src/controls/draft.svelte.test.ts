// @vitest-environment jsdom
import { flushSync } from "svelte";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { Draft } from "./draft.svelte.ts";

// It is made in no component here. Svelte puts code of its own around an `await`, which is not there yet.
vi.mock("svelte", (original) =>
  original<object>().then((svelte) => ({ ...svelte, onDestroy: () => {} })),
);

let value = $state("5");
let send: (typed: string) => Promise<boolean>;
let draft: Draft;
let stop: () => void;

beforeEach(() => {
  value = "5";
  stop = $effect.root(() => {
    draft = new Draft({ value: () => value, send: (typed) => send(typed), dropped: () => {} });
  });
  flushSync();
});
afterEach(() => stop());

it("what is typed can be sent again when the sending broke, and gives way to another value", async () => {
  const sent: string[] = [];
  send = async (typed) => {
    sent.push(typed);
    throw new Error("The connection is lost.");
  };
  draft.type("6");
  await expect(draft.send()).rejects.toThrow("The connection is lost.");
  await expect(draft.send()).rejects.toThrow("The connection is lost.");
  expect([sent, draft.text]).toEqual([["6", "6"], "6"]);
  value = "7";
  flushSync();
  expect(draft.text).toBeNull();
});

it("what is typed stays while two values before it are on their way, and each goes once", async () => {
  const answers: (() => void)[] = [];
  const sent: string[] = [];
  send = (typed) =>
    new Promise((done) => {
      sent.push(typed);
      answers.push(() => {
        value = typed;
        flushSync();
        done(true);
      });
    });
  draft.type("6");
  const first = draft.send();
  draft.type("7");
  const second = draft.send();
  answers[0]?.();
  await first;
  void draft.send();
  expect(sent).toEqual(["6", "7"]);
  draft.type("78");
  answers[1]?.();
  await second;
  expect(draft.text).toBe("78");
});

it("the value that shows is sent as well while another one is on its way", async () => {
  const answers: (() => void)[] = [];
  const sent: string[] = [];
  send = (typed) =>
    new Promise((done) => {
      sent.push(typed);
      answers.push(() => {
        value = typed;
        flushSync();
        done(true);
      });
    });
  draft.type("6");
  const first = draft.send();
  draft.type("5");
  const second = draft.send();
  answers[0]?.();
  await first;
  answers[1]?.();
  await second;
  expect([sent, value, draft.text]).toEqual([["6", "5"], "5", null]);
  draft.type("5");
  await draft.send();
  expect(sent).toHaveLength(2);
});
