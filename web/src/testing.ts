/** Runs before each test file: how long the tests wait, and what jsdom's pages lack. */
import { vi } from "vitest";

/** For how long a test waits for what is to come, in milliseconds. A second, as they wait by themselves, is too short on a busy computer. */
const patience = 5000;
const { waitFor } = vi;
vi.waitFor = (check, options = patience) => waitFor(check, options);

// The pages have no layout, so nothing in them has a size.
if (typeof HTMLElement !== "undefined") {
  const { configure } = await import("@testing-library/svelte");
  configure({ asyncUtilTimeout: patience });
  // Without a height the tree would draw only its first rows.
  Object.defineProperty(HTMLElement.prototype, "clientHeight", { configurable: true, value: 600 });
  globalThis.IntersectionObserver ??= class {
    observe() {}
    unobserve() {}
    disconnect() {}
  } as never;
  globalThis.ResizeObserver = class {
    observe(): void {}
    unobserve(): void {}
    disconnect(): void {}
  };
  Element.prototype.scrollIntoView = () => {};
  // They draw nothing either.
  HTMLCanvasElement.prototype.getContext = () => null;
}
