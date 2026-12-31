import { describe, expect, it } from "vitest";
import { GlHost } from "./host.ts";

/** A canvas whose stand-in context can be lost and given back. */
class FakeCanvas extends EventTarget {
  lost = false;
  /** Which corner of a triangle it was told to go by, each time. */
  readonly told: number[] = [];
  readonly style = { opacity: "" };

  getContext(): object {
    return {
      isContextLost: () => this.lost,
      getExtension: () => ({
        FIRST_VERTEX_CONVENTION_WEBGL: 7,
        provokingVertexWEBGL: (which: number) => this.told.push(which),
      }),
    };
  }

  lose(): Event {
    this.lost = true;
    const event = new Event("webglcontextlost", { cancelable: true });
    this.dispatchEvent(event);
    return event;
  }

  restore(): void {
    this.lost = false;
    this.dispatchEvent(new Event("webglcontextrestored"));
  }
}

/** A host on such a canvas, and the numbers of what was made on it and dropped. */
function hosted() {
  const canvas = new FakeCanvas();
  const made: number[] = [];
  const dropped: number[] = [];
  const host = new GlHost(canvas as unknown as HTMLCanvasElement, () => {
    const number = made.length + 1;
    made.push(number);
    return () => dropped.push(number);
  });
  return { canvas, host, made, dropped };
}

describe("GlHost", () => {
  it("makes everything again after a lost context comes back", () => {
    const { canvas, host, made, dropped } = hosted();
    host.make();

    expect(canvas.lose().defaultPrevented).toBe(true); // so the browser gives it back
    expect([made, dropped]).toEqual([[1], [1]]);
    canvas.restore();
    expect([made, dropped]).toEqual([[1, 2], [1]]);
  });

  it("hides the canvas while it is lost, on which the browser draws a white page", () => {
    const { canvas } = hosted();
    canvas.lose();
    expect(canvas.style.opacity).toBe("0");
    canvas.restore();
    expect(canvas.style.opacity).toBe("");
  });

  it("drops what there was when there is something else to make", () => {
    const { host, made, dropped } = hosted();
    host.make();
    host.make();
    expect([made, dropped]).toEqual([[1, 2], [1]]);
  });

  it("goes by a triangle's first corner, also after it was lost", () => {
    const { canvas, host } = hosted();
    host.make();
    canvas.lose();
    canvas.restore();
    expect(canvas.told).toEqual([7, 7]);
  });

  it("waits with something else to make until a lost context is back", () => {
    const { canvas, host, made } = hosted();
    canvas.lose();
    host.make();
    expect(made).toEqual([]);
    canvas.restore();
    expect(made).toEqual([1]);
  });

  it("says when all is there again, at once for a context that is not lost", async () => {
    const { canvas, host, made } = hosted();
    host.make();
    await host.back();
    canvas.lose();
    const count = host.back().then(() => made.length);
    expect(host.isLost).toBe(true);
    canvas.restore();
    expect([await count, host.isLost]).toEqual([2, false]);
  });
});
