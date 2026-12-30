/** What Chromium tells of a wheel besides the standard's deltas. */
type Ticks = { wheelDeltaX?: number; wheelDeltaY?: number };

/** A notch in it, and in the standard's deltas where it is not told. */
const [ticks, pixels] = [120, 100];

/**
 * How many notches a wheel has turned, forward above 0, along an axis of the page. It is a part of one for a wheel that turns in
 * finer steps. What a notch is in the standard's deltas goes by the page's scale and by a setting of Windows.
 */
export function notchesOf(event: WheelEvent, axis: "X" | "Y" = "Y"): number {
  const told = (event as Ticks)[`wheelDelta${axis}`];
  // No -0 for a wheel that stands still along it.
  return told ? told / ticks : -event[`delta${axis}`] / pixels || 0;
}
