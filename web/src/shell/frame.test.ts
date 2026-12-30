// @vitest-environment jsdom
import { beforeEach, describe, expect, it, vi } from "vitest";
import { answered, type FakeCore } from "../bridge/testing.ts";
import { Frame } from "./frame.svelte.ts";
import { about, aCore, askedOf } from "./testing.ts";

let core: FakeCore;
let mayClose: ReturnType<typeof vi.fn<() => Promise<boolean>>>;
// Whether the window still waits for the page.
let held = true;

const ofWindow = () => core.names.filter((name) => name.startsWith("window."));
function aFrame(state: { maximized: boolean } | null): Frame {
  const done = () => answered();
  ({ core } = aCore({
    "window.state": () => answered(state),
    "window.painted": done,
    "window.scale": done,
    "window.minimize": done,
    "window.maximize": done,
    "window.close": done,
    "window.hold": () => answered(held),
    "window.closeNow": done,
  }));
  return new Frame(mayClose);
}

beforeEach(() => {
  mayClose = vi.fn(async () => true);
  held = true;
});

describe("the window", () => {
  it("says how it stands, and the page follows", async () => {
    const frame = aFrame({ maximized: false });
    await frame.start();
    expect([frame.state, frame.about]).toEqual([{ maximized: false }, about]);
    core.tell({ event: "window.changed", payload: { maximized: true } });
    expect(frame.state).toEqual({ maximized: true });
  });

  it("shows the page once it has painted", async () => {
    const frame = aFrame({ maximized: false });
    // Whether there is a window is not known yet.
    await frame.appear();
    await frame.start();
    const painted = frame.appear();
    expect(ofWindow()).toEqual(["window.state", "window.about"]);
    await painted;
    expect(ofWindow().slice(2)).toEqual(["window.painted"]);
  });

  it("does what its buttons say", async () => {
    const frame = aFrame({ maximized: false });
    await frame.start();
    frame.minimize();
    frame.maximize();
    frame.close();
    frame.scale(120);
    expect(ofWindow().slice(2)).toEqual([
      "window.minimize",
      "window.maximize",
      "window.close",
      "window.scale",
    ]);
    expect(askedOf(core, "window.scale")).toEqual([{ percent: 120 }]);
  });

  it("is not there in a browser, and nothing is asked of it", async () => {
    const frame = aFrame(null);
    await frame.start();
    frame.scale(120);
    await frame.appear();
    expect(ofWindow()).toEqual(["window.state", "window.about"]);
  });
});

describe("closing it", () => {
  const closing = { event: "window.closing", payload: null };
  const answers = () => ofWindow().filter((name) => /hold|closeNow/.test(name));

  it("is answered at once, and it closes when it may", async () => {
    aFrame({ maximized: false });
    core.tell(closing);
    expect(answers()).toEqual(["window.hold"]);
    await vi.waitFor(() => expect(answers()).toEqual(["window.hold", "window.closeNow"]));
  });

  it("does not happen when the user would rather stay", async () => {
    mayClose.mockResolvedValue(false);
    aFrame({ maximized: false });
    core.tell(closing);
    await vi.waitFor(() => expect(mayClose).toHaveBeenCalledOnce());
    await new Promise((resolve) => setTimeout(resolve, 10));
    expect(answers()).toEqual(["window.hold"]);
  });

  it("is not the page's to decide once the window has asked the user itself", async () => {
    held = false;
    aFrame({ maximized: false });
    core.tell(closing);
    await new Promise((resolve) => setTimeout(resolve, 10));
    expect(mayClose).not.toHaveBeenCalled();

    held = true;
    core.tell(closing);
    await vi.waitFor(() => expect(answers().at(-1)).toBe("window.closeNow"));
  });

  it("is asked about once, however often the user wants to", async () => {
    let answer = (_may: boolean) => {};
    mayClose.mockReturnValue(new Promise((resolve) => (answer = resolve)));
    aFrame({ maximized: false });
    core.tell(closing, closing);
    expect(answers()).toEqual(["window.hold", "window.hold"]);
    await vi.waitFor(() => expect(mayClose).toHaveBeenCalledOnce());

    answer(false);
    await new Promise((resolve) => setTimeout(resolve, 10));
    mayClose.mockResolvedValue(true);
    core.tell(closing);
    await vi.waitFor(() => expect(answers().at(-1)).toBe("window.closeNow"));
  });
});
