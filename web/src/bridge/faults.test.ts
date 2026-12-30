// @vitest-environment jsdom
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { connect, errorText, logFault, Refusal } from "./bridge.ts";
import { faultText, followFaults } from "./faults.ts";
import { FakeCore } from "./testing.ts";

const log = vi.fn();
let stop: () => void;
beforeEach(() => {
  log.mockClear();
  stop = followFaults(log);
});
afterEach(() => stop());

const thrown = (error: unknown, message = "") =>
  // Handled, or the test would fail with it.
  window.dispatchEvent(
    new ErrorEvent("error", {
      ...{ error, message, cancelable: true, filename: "index.js", lineno: 3, colno: 4 },
    }),
  );
const rejected = (reason: unknown) =>
  window.dispatchEvent(Object.assign(new Event("unhandledrejection"), { reason }));

it("says what a fault is, where it came from and what caused it", () => {
  const cause = new RangeError("Too far");
  const text = faultText(new TypeError("No list", { cause }));
  expect(text).toMatch(/^TypeError: No list\n\s+at .*faults\.test/);
  expect(text).toMatch(/\nbecause of RangeError: Too far\n\s+at /);
  expect(faultText("a text")).toBe("a text");
  expect(faultText(undefined)).toBe("undefined");
  expect(faultText("a".repeat(50_000))).toHaveLength(16_000);
});

it("has the message of an error without a stack", () => {
  const error = new Error("No");
  Object.assign(error, { stack: undefined });
  expect(faultText(error)).toBe("Error: No");
});

it("passes on what nothing catches", () => {
  const [error, reason] = [new Error("One"), new Error("Two")];
  thrown(error);
  rejected(reason);
  thrown(null, "Script error.");
  expect(log.mock.calls).toEqual([
    ["not caught", error],
    ["not caught in a promise", reason],
    ["not caught", "Script error.\n    at index.js:3:4"],
  ]);
  stop();
  thrown(error);
  expect(log).toHaveBeenCalledTimes(3);
});

it("leaves out what is no fault", () => {
  const canceled = Object.assign(new Error("Canceled"), { name: "Canceled" });
  thrown(null, "ResizeObserver loop completed with undelivered notifications.");
  thrown(canceled);
  rejected(canceled);
  expect(log).not.toHaveBeenCalled();
});

it("goes to the core's log, as does an error that is shown and is no refusal of the core's", () => {
  const core = new FakeCore(() => undefined);
  connect(core);
  logFault("not caught", "a text");
  expect(errorText(new Refusal("noMap", "No map is open."))).toBe("No map is open.");
  expect(errorText(new TypeError("No list"))).toBe("No list");
  expect(core.asked).toEqual([
    { command: "window.fault", args: { where: "not caught", text: "a text" } },
    {
      command: "window.fault",
      args: { where: "shown", text: expect.stringMatching(/^TypeError: No list\n/) },
    },
  ]);
});

it("handles cyclic causes and null-prototype thrown values without crashing", () => {
  const first = new Error("First");
  const second = new Error("Second", { cause: first });
  first.cause = second;
  expect(faultText(first)).toContain("[cyclic cause: Error: First]");

  const bare = Object.create(null) as unknown;
  expect(faultText(bare)).toBe("[object Object]");
  expect(errorText(bare)).toBe("[object Object]");
});
