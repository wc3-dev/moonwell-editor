import { vec4 } from "gl-matrix";
import { describe, expect, it } from "vitest";
import {
  anchored,
  eye,
  eyeKeptIn,
  flown,
  framed,
  looked,
  numpadView,
  orbited,
  panned,
  pixelsPerUnit,
  ray,
  turned,
  unitsPerPixel,
  type View,
  viewProjection,
  type Way,
  zoomed,
} from "./camera.ts";

const down: View = { x: 100, y: 200, z: 0, distance: 1000, yaw: 0, pitch: Math.PI / 2 };

describe("ray", () => {
  it("from the middle of the screen passes over the target, straight down", () => {
    const { origin, direction } = ray(down, 800, 600, 400, 300);
    const t = (0 - (origin[2] ?? 0)) / (direction[2] ?? 1);
    expect((origin[0] ?? 0) + t * (direction[0] ?? 0)).toBeCloseTo(100, 1);
    expect((origin[1] ?? 0) + t * (direction[1] ?? 0)).toBeCloseTo(200, 1);
    expect(direction[2]).toBeCloseTo(-1, 3);
  });

  it("from the top of the screen looks further north when looking north", () => {
    const view: View = { ...down, pitch: Math.PI / 4 };
    const middle = ray(view, 800, 600, 400, 300).direction;
    const top = ray(view, 800, 600, 400, 0).direction;
    expect(top[1] ?? 0).toBeGreaterThan(middle[1] ?? 0);
  });
});

describe("pixelsPerUnit", () => {
  it("is how far apart two points a unit apart show where the camera looks", () => {
    const matrix = viewProjection(down, 800, 600);
    const across = (x: number) => {
      const [clip = 0, , , w = 1] = vec4.transformMat4(vec4.create(), [x, 200, 0, 1], matrix);
      return (clip / w) * 400;
    };
    expect(across(101) - across(100)).toBeCloseTo(pixelsPerUnit(down, 600), 3);
  });
});

describe("viewProjection", () => {
  it("puts the target in the middle of the screen", () => {
    const matrix = viewProjection({ ...down, pitch: 1 }, 800, 600);
    const at = vec4.transformMat4(vec4.create(), [100, 200, 0, 1], matrix);
    expect((at[0] ?? 0) / (at[3] ?? 1)).toBeCloseTo(0, 4);
    expect((at[1] ?? 0) / (at[3] ?? 1)).toBeCloseTo(0, 4);
  });
});

describe("unitsPerPixel", () => {
  it("goes by how far a point is in the direction of view", () => {
    const here = unitsPerPixel(down, 600);
    expect(unitsPerPixel(down, 600, [100, 200, 500])).toBeCloseTo(here / 2);
    expect(unitsPerPixel(down, 600, [900, -300, 0])).toBeCloseTo(here);
    expect(unitsPerPixel(down, 600, [100, 200, 1500])).toBeLessThan(0);
  });
});

describe("what is too near to see", () => {
  it("ends at the game's 100 from its own distance on, and nearer as the camera is nearer", () => {
    const depth = (distance: number, from: number) => {
      const matrix = viewProjection({ ...down, distance }, 800, 600);
      const [, , z = 0, w = 1] = vec4.transformMat4(
        vec4.create(),
        [100, 200, distance - from, 1],
        matrix,
      );
      return z / w;
    };
    expect(depth(1650, 100)).toBeCloseTo(-1, 3);
    expect(depth(8000, 100)).toBeCloseTo(-1, 3);
    expect(depth(400, 25)).toBeCloseTo(-1, 3);
    expect(depth(200, 12.5)).toBeCloseTo(-1, 3);
  });
});

describe("moving the camera", () => {
  it("pans along the ground the way it looks", () => {
    const north = panned({ ...down, yaw: 0 }, 0, 50);
    expect(north.x).toBeCloseTo(100, 6);
    expect(north.y).toBeCloseTo(250, 6);
    const east = panned({ ...down, yaw: Math.PI / 2 }, 0, 50);
    expect(east.x).toBeCloseTo(150, 6);
    expect(east.y).toBeCloseTo(200, 6);
    const right = panned({ ...down, yaw: 0 }, 50, 0);
    expect(right.x).toBeCloseTo(150, 6);
  });

  it("zooms in and out within limits", () => {
    expect(zoomed(down, 1).distance).toBeLessThan(1000);
    expect(zoomed(down, -1).distance).toBeGreaterThan(1000);
    expect(zoomed(down, 1000).distance).toBeGreaterThan(0);
    expect(zoomed(down, -1000).distance).toBeLessThanOrEqual(20000);
  });

  it("turns and keeps the pitch between straight up and straight down", () => {
    expect(turned(down, 1, 0).yaw).toBeCloseTo(1, 6);
    expect(turned(down, 0, 5).pitch).toBeLessThanOrEqual(Math.PI / 2);
    expect(turned(down, 0, -5).pitch).toBeGreaterThan(-Math.PI / 2);
  });
});

describe("a view that leans", () => {
  const leaning: View = { ...down, pitch: 1, roll: Math.PI / 6 };
  const onScreen = (view: View, x: number, y: number) => {
    const at = vec4.transformMat4(vec4.create(), [x, y, 0, 1], viewProjection(view, 600, 600));
    return [(at[0] ?? 0) / (at[3] ?? 1), (at[1] ?? 0) / (at[3] ?? 1)] as const;
  };

  // World Editor's look through a camera with a roll of 30 (seen in 3.0.1).
  it("has what it sees go round against the clock", () => {
    const [x, y] = onScreen(leaning, 200, 200);
    expect(Math.atan2(y, x)).toBeCloseTo(Math.PI / 6);
    expect(onScreen(leaning, 100, 200)).toEqual([expect.closeTo(0), expect.closeTo(0)]);
  });

  it("pans to where the screen's sides are, and stays leaning", () => {
    const right = panned({ ...leaning, pitch: Math.PI / 2 }, 50, 0);
    const [x, y] = onScreen({ ...leaning, pitch: Math.PI / 2 }, right.x, right.y);
    expect([x > 0, y]).toEqual([true, expect.closeTo(0)]);
    expect(right.roll).toBe(leaning.roll);
    expect(zoomed(leaning, 1).roll).toBe(leaning.roll);
  });

  it("stands upright once it is turned", () => {
    const views = [
      looked(leaning, 5, 0),
      orbited(leaning, 5, 0),
      numpadView(leaning, "Numpad7", false),
    ];
    expect(views.map((view) => view?.roll ?? 0)).toEqual([0, 0, 0]);
  });
});

describe("Blender's keys and mouse", () => {
  const view: View = { x: 0, y: 0, z: 0, distance: 1000, yaw: 0.3, pitch: 0.7 };
  const deg = (d: number) => (d * Math.PI) / 180;

  it("numpad 1, 3 and 7 look from the front, the right and the top; Ctrl from the opposite side", () => {
    expect(numpadView(view, "Numpad1", false)).toMatchObject({ yaw: 0, pitch: 0 });
    expect(numpadView(view, "Numpad1", true)).toMatchObject({ yaw: Math.PI, pitch: 0 });
    expect(numpadView(view, "Numpad3", false)).toMatchObject({ yaw: -Math.PI / 2, pitch: 0 });
    expect(numpadView(view, "Numpad3", true)).toMatchObject({ yaw: Math.PI / 2, pitch: 0 });
    expect(numpadView(view, "Numpad7", false)?.pitch).toBeCloseTo(Math.PI / 2, 6);
    expect(numpadView(view, "Numpad7", true)?.pitch ?? 0).toBeLessThan(-1.5);
  });

  it("numpad 4, 6, 8 and 2 orbit by 15 degrees, 9 turns to the other side, Ctrl with them pans", () => {
    expect(numpadView(view, "Numpad4", false)?.yaw).toBeCloseTo(0.3 + deg(15), 6);
    expect(numpadView(view, "Numpad6", false)?.yaw).toBeCloseTo(0.3 - deg(15), 6);
    expect(numpadView(view, "Numpad8", false)?.pitch).toBeCloseTo(0.7 + deg(15), 6);
    expect(numpadView(view, "Numpad2", false)?.pitch).toBeCloseTo(0.7 - deg(15), 6);
    expect(numpadView(view, "Numpad9", false)?.yaw).toBeCloseTo(0.3 + Math.PI, 6);
    const panned = numpadView(view, "Numpad6", true);
    expect(panned?.yaw).toBe(0.3);
    expect(panned?.x ?? 0).toBeGreaterThan(0);
  });

  it("numpad 6 goes from the front to the right in six steps, and 4 to the left", () => {
    const front: View = { ...view, yaw: 0, pitch: 0 };
    const sixTimes = (code: string) => {
      let at = front;
      for (let times = 0; times < 6; times++) at = numpadView(at, code, false) ?? at;
      return at.yaw;
    };
    expect(sixTimes("Numpad6")).toBeCloseTo(numpadView(front, "Numpad3", false)?.yaw ?? 0, 6);
    expect(sixTimes("Numpad4")).toBeCloseTo(numpadView(front, "Numpad3", true)?.yaw ?? 0, 6);
  });

  it("numpad + and - zoom; other keys do nothing", () => {
    expect(numpadView(view, "NumpadAdd", false)?.distance ?? 0).toBeLessThan(1000);
    expect(numpadView(view, "NumpadSubtract", false)?.distance ?? 0).toBeGreaterThan(1000);
    expect(numpadView(view, "KeyA", false)).toBeNull();
    // Those mirror what is chosen.
    expect(numpadView(view, "NumpadAdd", true)).toBeNull();
    expect(numpadView(view, "NumpadSubtract", true)).toBeNull();
  });

  it("a drag orbits: what is near goes with the mouse, to the side and up and down", () => {
    const { x, y } = panned(view, 0, -300);
    const spot = (seen: View) => {
      const matrix = viewProjection(seen, 800, 600);
      const [across = 0, up = 0, , w = 1] = vec4.transformMat4(vec4.create(), [x, y, 0, 1], matrix);
      return { across: across / w, up: up / w };
    };
    const before = spot(view);
    expect(spot(orbited(view, 40, 0)).across).toBeGreaterThan(before.across);
    expect(spot(orbited(view, 0, 40)).up).toBeLessThan(before.up);
  });

  it("a drag keeps what it turns the view round where it is on the screen", () => {
    const round = [300, 200, 50] as const;
    const spot = (seen: View) => {
      const matrix = viewProjection(seen, 800, 600);
      const [x = 0, y = 0, , w = 1] = vec4.transformMat4(vec4.create(), [...round, 1], matrix);
      return [x / w, y / w];
    };
    const moved = orbited(view, 100, 50, round);
    expect(moved.yaw).not.toBe(view.yaw);
    const [x = 0, y = 0] = spot(view);
    expect(spot(moved)).toEqual([expect.closeTo(x, 4), expect.closeTo(y, 4)]);
    // By itself it is what the camera looks at that stays.
    expect(orbited(view, 100, 50)).toMatchObject({ x: 0, y: 0, z: 0 });
  });

  it("a drag never takes the camera under what it looks at, unless it is there", () => {
    expect(orbited(view, 0, -5000).pitch).toBeGreaterThan(0);
    expect(orbited({ ...view, pitch: -0.5 }, 0, -10).pitch).toBe(-0.5);
  });

  it("Home frames a rectangle: its middle, from far enough to see it all", () => {
    const all = framed(view, { left: -1000, bottom: -500, right: 3000, top: 1500 }, 1);
    expect([all.x, all.y]).toEqual([1000, 500]);
    // A 4000-wide area under a 60-degree field of view needs the camera at least 3464 away.
    expect(all.distance).toBeGreaterThan(3464);
    expect([all.yaw, all.pitch]).toEqual([view.yaw, view.pitch]);
  });

  it("Home on the largest map sees its far edge, and the wheel zooms on from there", () => {
    // 480 tiles across, as the game's largest maps are, seen at the game's own 56 degrees.
    const side = 480 * 128;
    const game: View = { ...view, yaw: 0, pitch: (56 * Math.PI) / 180 };
    const half = side / 2;
    const all = framed(game, { left: -half, bottom: -half, right: half, top: half }, 800 / 600);
    const matrix = viewProjection(all, 800, 600);
    const clip = vec4.transformMat4(vec4.create(), [0, half, 0, 1], matrix);
    expect((clip[2] ?? 0) / (clip[3] ?? 1)).toBeLessThan(1);
    const nearer = zoomed(all, 1).distance;
    expect(nearer).toBeCloseTo(all.distance * 0.88, 0);
    expect(zoomed(all, -1).distance).toBe(all.distance);
  });
});

describe("flying", () => {
  const view: View = { x: 0, y: 0, z: 0, distance: 1000, yaw: 0.3, pitch: 0.7 };
  const at = (seen: View) => [...eye(seen)].map((each) => expect.closeTo(each, 2));

  it("looks around from where the camera is: with the mouse to the right it looks right, down it looks down", () => {
    const moved = looked(view, 100, 50);
    expect([...eye(moved)]).toEqual(at(view));
    expect(moved.yaw).toBeGreaterThan(view.yaw);
    expect(moved.pitch).toBeGreaterThan(view.pitch);
    expect(looked(view, 0, -5000).pitch).toBeLessThan(-1.5);
  });

  it("goes the way it looks, to its right, and straight up", () => {
    const level: View = { ...view, yaw: Math.PI / 2, pitch: 0 };
    const [x = 0, y = 0, z = 0] = eye(level);
    const far = (way: Partial<Way>) => [
      ...eye(flown(level, { right: 0, ahead: 0, up: 0, ...way })),
    ];
    const from = (dx: number, dy: number, dz: number) =>
      [x + dx, y + dy, z + dz].map((each) => expect.closeTo(each, 1));
    expect(far({ ahead: 100 })).toEqual(from(100, 0, 0));
    expect(far({ right: 100 })).toEqual(from(0, -100, 0));
    expect(far({ up: 100 })).toEqual(from(0, 0, 100));
    expect(eye(flown(view, { right: 0, ahead: 100, up: 0 }))[2]).toBeLessThan(eye(view)[2] ?? 0);
  });

  it("goes by another point in the middle of the view without moving", () => {
    const [x = 0, y = 0, z = 0] = eye(view);
    // Half as far away on the same line.
    const near = anchored(view, [x / 2, y / 2, z / 2]);
    expect(near.distance).toBeCloseTo(500, 2);
    expect([...eye(near)]).toEqual(at(view));
  });

  it("goes only so far outside the bounds, but does not jump back from further out", () => {
    const bounds = { left: 0, bottom: 0, right: 1000, top: 1000 };
    const away = { ...view, x: 90000 };
    expect(eye(eyeKeptIn(away, view, bounds))[0]).toBeCloseTo(3048, 1);
    expect(eye(eyeKeptIn({ ...away, x: 90001 }, away, bounds))[0]).toBeCloseTo(eye(away)[0], 1);
  });
});
