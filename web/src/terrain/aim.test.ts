import { describe, expect, it } from "vitest";
import type { CameraMark } from "../bridge/index.ts";
import { aimOf, viewThrough } from "./aim.ts";

describe("a camera of the map's", () => {
  // As the game's own: from the south, 56 degrees down.
  const view = { x: 10, y: 20, z: 0, distance: 1650, yaw: 0, pitch: (56 * Math.PI) / 180 };

  it("looks as the view does", () => {
    const aim = aimOf(view);
    expect(aim).toMatchObject({ x: 10, y: 20, distance: 1650, rotation: 90 });
    expect(aim.angleOfAttack).toBeCloseTo(304);
  });

  it("is looked through", () => {
    const through = viewThrough(aimOf({ ...view, yaw: 1 }) as CameraMark);
    expect(through).toMatchObject({ x: 10, y: 20, distance: 1650 });
    expect([through.yaw, through.pitch]).toEqual([expect.closeTo(1), expect.closeTo(view.pitch)]);
    const down = viewThrough({ ...aimOf(view), angleOfAttack: 270 } as CameraMark);
    expect(down.pitch).toBeLessThan(Math.PI / 2);
  });
});
