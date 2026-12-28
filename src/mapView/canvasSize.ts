/** Watches how many of the screen's pixels an element has room for: that is another on a screen of another scale too. */
export function watchSize(element: Element, tell: (size: ResizeObserverSize) => void): () => void {
  const sized = new ResizeObserver((entries) => {
    const size = entries.at(-1)?.devicePixelContentBoxSize[0];
    if (size) tell(size);
  });
  sized.observe(element, { box: "device-pixel-content-box" });
  return () => sized.disconnect();
}

/**
 * Gives a canvas as many pixels as the screen has where it shows. True when it had another size, which empties it.
 * @param size How many those are; without it, until that is known, by the page's pixels, which are rounded: one more or less on a
 * screen of 125, 150 or 175 %.
 */
export function fitToScreen(canvas: HTMLCanvasElement, size?: ResizeObserverSize): boolean {
  const scale = window.devicePixelRatio || 1;
  const width = Math.max(1, size?.inlineSize ?? Math.round(canvas.clientWidth * scale));
  const height = Math.max(1, size?.blockSize ?? Math.round(canvas.clientHeight * scale));
  if (canvas.width === width && canvas.height === height) return false;
  canvas.width = width;
  canvas.height = height;
  return true;
}
