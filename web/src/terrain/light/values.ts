/** The values of a light over the day, as the page shows them. */
import type { LightPoint, LightQuality, LightTimeline } from "../../bridge/index.ts";
import { hexText, numberOf, pointed, t } from "../../controls/index.ts";

/** What a value is: a colour, a strength, or a place in the sky. */
export type ValueSort = "color" | "number" | "direction";

export const qualities: Record<LightQuality, { name: string; sort: ValueSort }> = {
  color: { name: t("terrain.light.color"), sort: "color" },
  intensity: { name: t("terrain.light.intensity"), sort: "number" },
  ambientColor: { name: t("terrain.light.ambientColor"), sort: "color" },
  ambientIntensity: { name: t("terrain.light.ambientIntensity"), sort: "number" },
  shadowIntensity: { name: t("terrain.light.shadowIntensity"), sort: "number" },
  direction: { name: t("terrain.light.direction"), sort: "direction" },
};

/** An hour as a clock has it, `18:30`. */
export function clock(hour: number): string {
  const minutes = Math.round(hour * 60);
  const two = (number: number) => `${number}`.padStart(2, "0");
  return `${two(Math.floor(minutes / 60))}:${two(minutes % 60)}`;
}

/** The hour that a text says, `18:30`, `18.5` or `18`; null for none of the day. */
export function readClock(text: string): number | null {
  const [, hours = "", minutes = "0"] = /^\s*(\d{1,2})\s*:\s*(\d{1,2})\s*$/.exec(text) ?? [];
  const hour = hours
    ? Number(hours) + Number(minutes) / 60
    : Number(pointed(text).trim() || Number.NaN);
  return hour >= 0 && hour <= 24 && Number(minutes) < 60 ? hour : null;
}

const limited = (part: number) => Math.min(Math.max(part, 0), 1);

/** A colour of red, green and blue from 0 to 1 as `#rrggbb`. */
export function hexOfColor(color: readonly number[]): string {
  const [red = 0, green = 0, blue = 0] = color.map((part) => Math.round(limited(part) * 255));
  return hexText(red * 0x10000 + green * 0x100 + blue);
}

/** The same the other way round. */
export function colorOfHex(hex: string): [number, number, number] {
  const color = numberOf(hex);
  return [(color >> 16) / 255, ((color >> 8) & 0xff) / 255, (color & 0xff) / 255];
}

/** Where a lamp stands: its bearing, 0 in the north and 90 in the east, and how high over the horizon, both in degrees. */
export type Stand = { bearing: number; height: number };

const degrees = 180 / Math.PI;

/**
 * Where a lamp stands by its place in the sky seen from above, whose horizon is 1 from the middle.
 * @param upright The bearing of one that stands straight up, whose place has none.
 */
export function standOf([east = 0, north = 0]: readonly number[], upright = 0): Stand {
  const out = Math.hypot(east, north);
  const bearing = out < 1e-4 ? upright : (Math.atan2(east, north) * degrees + 360) % 360;
  return { bearing, height: 90 - 2 * Math.atan(out) * degrees };
}

/** The same the other way round. */
export function placeOf({ bearing, height }: Stand): [east: number, north: number] {
  const out = Math.tan((90 - height) / 2 / degrees);
  return [Math.sin(bearing / degrees) * out, Math.cos(bearing / degrees) * out];
}

/** The points a value's line goes straight between, from midnight to midnight. */
export function lineOf({ points, line }: Pick<LightTimeline, "points" | "line">): LightPoint[] {
  if (line) {
    return line.map((value, at) => ({ hour: (at / (line.length - 1)) * 24, value }));
  }
  const [first, last] = [points[0], points.at(-1)];
  if (!first || !last) return [];
  return [{ ...first, hour: 0 }, ...points, { ...last, hour: 24 }];
}

/** A value at an hour. */
export function valueAt(timeline: Pick<LightTimeline, "points" | "line">, hour: number): number[] {
  const line = lineOf(timeline);
  const next = line.findIndex((point) => point.hour >= hour);
  const [from, to] = [line[Math.max(next - 1, 0)], line[next < 0 ? line.length - 1 : next]];
  if (!from || !to) return [];
  const along = to.hour > from.hour ? limited((hour - from.hour) / (to.hour - from.hour)) : 1;
  return from.value.map((part, at) => part + ((to.value[at] ?? part) - part) * along);
}

/** How near two points come to each other: a minute. */
const least = 1 / 60;

/** Whether a point stays where it is: one at midnight does, as the day starts from it. */
export const staysAt = (points: readonly LightPoint[], point: number): boolean =>
  point === 0 && (points[0]?.hour ?? 0) <= 0;

/** Where a point can go that is moved to an hour: between those beside it. One at midnight stays there. */
export function hourBetween(points: readonly LightPoint[], point: number, hour: number): number {
  if (staysAt(points, point)) return 0;
  const [before, after] = [points[point - 1], points[point + 1]];
  const most = after ? after.hour - least : 24;
  return Math.max(Math.min(hour, most), Math.min(before ? before.hour + least : 0, most));
}

/** Whether two hours are the same, but for how the core rounds one. */
export const isHour = (hour?: number, other?: number, off = 0.0005): boolean =>
  hour !== undefined && other !== undefined && Math.abs(hour - other) <= off;

/**
 * Where a point of a value is after its points became others: at its hour, or at its place when it alone has another hour now. Null when
 * it is gone.
 */
export function againAt(
  before: readonly number[],
  point: number,
  now: readonly number[],
): number | null {
  const near = now.map((hour) => Math.abs(hour - (before[point] ?? Number.NaN)));
  const at = near.indexOf(Math.min(...near));
  if (at >= 0 && isHour(near[at], 0)) return at;
  const others = before.length === now.length && point < now.length;
  return others && now.every((hour, each) => each === point || isHour(hour, before[each]))
    ? point
    : null;
}
