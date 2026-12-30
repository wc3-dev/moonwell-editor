import { describe, expect, it } from "vitest";
import type { CameraMark } from "../bridge/index.ts";
import type { View } from "../mapView/index.ts";
import { aimOf, viewThrough } from "./aim.ts";

describe("a camera of the map's", () => {
  // As the game's own: from the south, 56 degrees down.
  const view = { x: 10, y: 20, z: 0, distance: 1650, yaw: 0, pitch: (56 * Math.PI) / 180 };

  const seen = (change: Partial<View> = {}, over = 0) => ({ camera: { ...view, ...change }, over });

  it("looks as the view does", () => {
    const aim = aimOf(seen());
    expect(aim).toMatchObject({ x: 10, y: 20, z: 0, distance: 1650, rotation: 90 });
    expect(aimOf(seen({ z: 900 }, 800)).z).toBe(800);
    expect(aim.angleOfAttack).toBeCloseTo(304);
  });

  it("is looked through", () => {
    const through = viewThrough(aimOf(seen({ yaw: 1 })) as CameraMark);
    expect(through).toMatchObject({ x: 10, y: 20, distance: 1650 });
    expect([through.yaw, through.pitch]).toEqual([expect.closeTo(1), expect.closeTo(view.pitch)]);
    expect(viewThrough(aimOf(seen({ roll: 0.5 })) as CameraMark).roll).toBeCloseTo(0.5);
    const down = viewThrough({ ...aimOf(seen()), angleOfAttack: 270 } as CameraMark);
    expect(down.pitch).toBeLessThan(Math.PI / 2);
  });

  it.each([56, 10, 1, 0, -1, -10, -40])(
    "is looked through as the view was that looks %i degrees down",
    (down) => {
      const aim = aimOf(seen({ pitch: (down * Math.PI) / 180 }));
      // The core keeps an angle from 0 up to 360, and a map's file can have one below that.
      const kept = (((aim.angleOfAttack ?? 0) % 360) + 360) % 360;
      for (const angleOfAttack of [kept, kept - 360]) {
        const through = viewThrough({ ...aim, angleOfAttack } as CameraMark);
        expect((through.pitch * 180) / Math.PI).toBeCloseTo(down);
      }
    },
  );

  it("draws as far as it has to, and no less far than it does", () => {
    expect(aimOf(seen())).not.toHaveProperty("farZ");
    expect(aimOf(seen({ distance: 15_607 })).farZ).toBe(31_300);
    expect(aimOf(seen({ distance: 15_607 }), 50_000)).not.toHaveProperty("farZ");
    expect(aimOf(seen(), 2000).farZ).toBe(3300);
  });
});
