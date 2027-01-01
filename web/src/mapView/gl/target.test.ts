import { expect, it, vi } from "vitest";
import { Target } from "./target.ts";
import { anyGl } from "./testing.ts";

vi.mock("./program.ts", () => ({ fullScreen: "", shaders: () => [], program: () => ({}) }));

/** A target on a card whose work ends as `wait` says. */
function waiting(wait: number): Target {
  const states = { TIMEOUT_EXPIRED: 1, CONDITION_SATISFIED: 2, WAIT_FAILED: 3, MAX_SAMPLES: 4 };
  const { gl } = anyGl();
  const calls: Record<string, unknown> = {
    ...states,
    getParameter: () => 4,
    fenceSync: () => ({}),
    clientWaitSync: () => wait,
    // The page is told of a lost one with an event, a moment later.
    isContextLost: () => false,
  };
  const card = new Proxy(gl, { get: (all, name) => calls[String(name)] ?? Reflect.get(all, name) });
  const target = new Target(card, false);
  target.begin(2, 2, [1, 1, 1]);
  return target;
}

it("gives its picture once the card has drawn it", async () => {
  expect(await waiting(2).pixels()).toHaveLength(2 * 2 * 4);
});

it("gives none when the wait fails, as for a card that is lost before the page is told", async () => {
  expect(await waiting(3).pixels()).toBeNull();
});
