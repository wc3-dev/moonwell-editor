/** Runs before each test file: what jsdom's pages lack. They have no layout, so nothing in them has a size. */
if (typeof HTMLElement !== "undefined") {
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
