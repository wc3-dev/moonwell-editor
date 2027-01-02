// @vitest-environment jsdom
import { vec4 } from "gl-matrix";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { type PlacedThing, type Scene, type TerrainChanges, toText } from "../bridge/index.ts";
import { viewProjection } from "./camera.ts";
import { startPrograms } from "./gl/program.ts";
import type { Asks } from "./gl/renderer.ts";
import { allLayers } from "./layers.ts";
import { type Host, MapView } from "./mapView.ts";
import type { Changed, Mark, Shown } from "./shown.ts";
import { cameraMark, fakeScreen, footman, regionMark, terrainBytes } from "./testing.ts";

/** Stands in for what draws: it says what it was made with, and what it was told since. */
type Drawer = {
  shown: Shown;
  asks: Asks;
  near: [number, number];
  told: string[];
  taken: Changed[];
  frames: number;
  /** Has all of the map be there. */
  arrive: () => void;
};
const drawers = vi.hoisted((): Drawer[] => []);
/** Whether what draws still loads the map. */
const loads = vi.hoisted(() => ({ now: false }));
const under = vi.hoisted(() => ({ number: 0 }));

vi.mock("./gl/program.ts", async (original) => ({
  ...(await original<typeof import("./gl/program.ts")>()),
  startPrograms: vi.fn(),
}));

vi.mock("./gl/renderer.ts", () => ({
  MapRenderer: class {
    readonly told: string[] = [];
    readonly taken: Changed[] = [];
    readonly moving = false;
    frames = 0;
    constructor(
      _: unknown,
      readonly shown: Shown,
      readonly asks: Asks,
      readonly near: [number, number],
    ) {
      drawers.push(this);
    }
    get loading() {
      return loads.now;
    }
    update = (part: string) => this.told.push(part);
    take = async (changed: Changed) => this.taken.push(changed);
    draw = () => this.frames++;
    pickAt = () => under.number;
    allLoaded = () => new Promise<void>((done) => (this.arrive = done));
    arrive = () => {};
    picture = () => null;
    dispose = () => this.told.push("gone");
  },
}));

const lost = { now: false };
const gl = {
  isContextLost: () => lost.now,
  getExtension: () => null,
  getParameter: () => "A graphics card",
  clearColor: () => {},
  clear: () => {},
};
let view: MapView;
let host: Host;
let moves: number;

beforeEach(() => {
  drawers.length = 0;
  under.number = 0;
  lost.now = false;
  moves = 0;
  host = {
    read: async () => null,
    moved: () => moves++,
    lost: () => {},
    changed: () => {},
    touchpad: () => false,
    flySpeed: () => 1000,
    setFlySpeed: () => {},
  };
  view = new MapView(host);
  view.canvas.getContext = (() => gl) as never;
});

/** A flat map of 4 by 4 tiles from the origin. */
const ground = terrainBytes(5, 5, () => 0);
const flat = (change: Partial<Scene> = {}) =>
  ({
    mode: "de",
    tileset: "L",
    columns: 5,
    rows: 5,
    left: 0,
    bottom: 0,
    cliffs: [],
    regions: [],
    cameras: [],
    water: {},
    ...change,
  }) as unknown as Scene;
const start = (player: number, x: number, y: number) =>
  footman({ kind: "startLocation", player, x, y });
/** What `terrain.changes` says when only these things are others. */
const changed = (things: PlacedThing[]) =>
  ({
    ground: null,
    cliffs: null,
    pathing: null,
    regions: null,
    cameras: null,
    gone: [],
    things,
  }) as unknown as TerrainChanges;
const at = () => [view.camera.x, view.camera.y];
function drawer(): Drawer {
  const last = drawers.at(-1);
  if (!last) throw new Error("Nothing draws.");
  return last;
}

type Point4 = [x: number, y: number, z: number, w: number];

describe("the camera", () => {
  it("starts over player 1's start location, else the map's middle", () => {
    view.show("A", flat(), ground, [start(1, 10, 20), start(0, 100, 200)]);
    expect(at()).toEqual([100, 200]);
    expect(drawer().near).toEqual([100, 200]);
    view.show("B", flat(), ground, [start(1, 10, 20)]);
    expect(at()).toEqual([256, 256]);
  });

  it("stays when the map is drawn anew, as in another graphics mode", () => {
    view.show("A", flat(), ground, []);
    view.move({ ...view.camera, x: 40, distance: 700 });
    view.show("A", flat({ mode: "sd" }), ground, []);
    expect([...at(), view.camera.distance]).toEqual([40, 256, 700]);
  });

  it("looks at the ground, however high that is", () => {
    const hill = terrainBytes(5, 5, () => 300);
    view.show("A", flat(), hill, []);
    expect(view.camera.z).toBe(300);
    view.move({ ...view.camera, z: 0 });
    expect(view.camera.z).toBe(300);
  });

  it("looks no further than a bit outside the map's camera bounds", () => {
    const camera = { left: 100, bottom: 200, right: 300, top: 400 };
    const bounds = { playable: camera, camera };
    const far = { ...view.camera, x: 9000, y: -9000 };
    view.show("A", flat({ bounds }), ground, []);
    view.move(far);
    expect(at()).toEqual([300 + 512, 200 - 512]);
    view.move({ ...far, x: 50, y: 450 });
    expect(at()).toEqual([50, 450]);

    // Without bounds, or with some that hold nothing, they are the map's edges.
    const nothing = { ...camera, right: 100 };
    for (const none of [null, { playable: camera, camera: nothing }]) {
      view.show("A", flat({ bounds: none }), ground, []);
      view.move(far);
      expect(at()).toEqual([512 + 512, -512]);
    }
  });

  it("goes anywhere once its bounds do not count", () => {
    view.show("A", flat(), ground, []);
    view.limited = false;
    view.move({ ...view.camera, x: 9000, y: -9000 });
    expect(at()).toEqual([9000, -9000]);
    view.limited = true;
    expect(at()).toEqual([512 + 512, -512]);
  });

  it("is within its bounds once they count again, unless it looks at a point in the air", () => {
    view.show("A", flat(), ground, []);
    view.limited = false;
    view.fly({ x: 256, y: 9000, z: 900, distance: 1000, yaw: 0, pitch: 0 });
    const before = view.eye;
    view.limited = true;
    expect(view.eye).toEqual(before);
  });

  it("has the game's distance and angles when it snaps to them", () => {
    view.show("A", flat(), ground, []);
    const { distance, yaw, pitch } = view.camera;
    const looks = () => [view.camera.distance, view.camera.yaw, view.camera.pitch];
    view.move({ ...view.camera, x: 100, distance: 700, yaw: 1, pitch: 1 });
    expect(looks()).toEqual([700, 1, 1]);
    view.snap();
    expect([at(), looks()]).toEqual([
      [100, 256],
      [distance, yaw, pitch],
    ]);
  });

  it("keeps the game's distance and angles while it is locked, but for one look", () => {
    view.show("A", flat(), ground, []);
    const { distance, yaw, pitch } = view.camera;
    const looks = () => [view.camera.distance, view.camera.yaw, view.camera.pitch];
    const elsewhere = { ...view.camera, x: 100, distance: 700, yaw: 1, pitch: 1 };
    view.move(elsewhere);
    view.locked = true;
    expect(looks()).toEqual([distance, yaw, pitch]);
    view.move({ ...elsewhere, x: 200 });
    expect([at(), looks()]).toEqual([
      [200, 256],
      [distance, yaw, pitch],
    ]);
    view.look(elsewhere);
    // An edit of the map leaves it.
    view.show("A", flat(), ground, []);
    expect([at(), looks()]).toEqual([
      [100, 256],
      [700, 1, 1],
    ]);
    view.move(view.camera);
    expect(looks()).toEqual([distance, yaw, pitch]);
  });

  it("keeps the look from elsewhere when the lock is set that there is already", () => {
    view.show("A", flat(), ground, []);
    view.locked = true;
    view.look({ ...view.camera, distance: 700 });
    view.locked = true;
    view.show("A", flat({ mode: "sd" }), ground, []);
    view.show("A", flat({ mode: "sd" }), ground, [], true);
    expect(view.camera.distance).toBe(700);
  });

  it("looks at a point over the ground for one look, and keeps it when the map is drawn anew", () => {
    const hill = terrainBytes(5, 5, () => 300);
    view.show("A", flat(), hill, []);
    expect([view.aloft, view.over]).toEqual([false, 0]);
    view.look({ ...view.camera, x: 100 }, 80);
    expect([view.aloft, view.over, view.camera.z]).toEqual([true, 80, 380]);
    const before = view.camera;
    view.show("A", flat({ mode: "sd" }), hill, []);
    expect(view.camera).toEqual(before);
    // Another map is not looked at so.
    view.show("B", flat(), hill, []);
    expect([view.aloft, view.over]).toEqual([false, 0]);
  });

  it("says how high over the ground it looks once an edit has raised that under it", () => {
    // Its own copy, which the edit writes to.
    view.show("A", flat(), ground.slice(), []);
    const before = view.eye;
    const raised = toText(new Uint8Array(terrainBytes(5, 5, () => 300)));
    view.change({ ...changed([]), ground: raised });
    // The picture does not jump.
    expect([view.eye, view.aloft, view.over]).toEqual([before, false, -300]);
    view.look(view.camera, view.over);
    expect(view.eye).toEqual(before);
    view.move(view.camera);
    expect(view.over).toBe(0);
  });

  it.each([0, 100])(
    "looks through a camera that is where it looks, %i up, and goes away from there again",
    (over) => {
      view.show("A", flat(), ground, []);
      view.look({ x: 300, y: 200, z: 0, distance: 0, yaw: 0, pitch: -0.5 }, over);
      // What lies on its line of sight, 200 ahead and up, is in the middle of the picture.
      const ahead = vec4.fromValues(300, 400, over + 200 * Math.tan(0.5), 1);
      const matrix = viewProjection(view.camera, 100, 100);
      const [x, y, , away] = vec4.transformMat4(vec4.create(), ahead, matrix) as Point4;
      expect([x / away, y / away]).toEqual([expect.closeTo(0), expect.closeTo(0)]);
      for (let notch = 0; notch < 40; notch++) {
        view.canvas.dispatchEvent(new WheelEvent("wheel", { deltaY: 100 }));
      }
      expect(view.camera.distance).toBeGreaterThan(50);
    },
  );

  it("comes back to how it was, also in the air, but not on another map", () => {
    view.show("A", flat(), ground, []);
    view.fly({ x: 256, y: 256, z: 900, distance: 1000, yaw: 0, pitch: 0 });
    const before = view.eye;
    const back = view.remember();
    view.frame({ left: 64, bottom: 32, right: 64, top: 32 });
    back();
    expect([view.aloft, view.eye]).toEqual([true, before]);
    view.show("B", flat(), ground, []);
    back();
    expect([view.aloft, at()]).toEqual([false, [256, 256]]);
  });

  describe("that flies", () => {
    const level = { x: 256, y: 256, z: 100, distance: 1000, yaw: 0, pitch: 0 };

    const limit = (limited: boolean) => {
      view.limited = limited;
    };
    it.each<[string, () => void]>([
      ["the page shows again, which sets the limit that it has", () => limit(true)],
      ["the bounds are switched off", () => limit(false)],
      ["an edit gives it a whole scene", () => view.show("A", flat(), ground, [])],
      ["another graphics mode is picked", () => view.show("A", flat({ mode: "sd" }), ground, [])],
      ["the map is read again", () => view.show("A", flat(), ground, [], true)],
    ])("stays in the air when %s", (_, does) => {
      view.show("A", flat(), ground, []);
      view.fly({ ...level, z: 900 });
      const before = view.eye;
      does();
      expect([view.aloft, view.eye]).toEqual([true, before]);
    });

    it.each<[string, () => void]>([
      ["Home", () => view.frameMap()],
      ["a click on the minimap", () => view.moveOver(128, 128)],
      ["a look at what is chosen", () => view.frame({ left: 64, bottom: 32, right: 64, top: 32 })],
    ])("looks from above with %s, after a look at the sky or up a hillside", (_, does) => {
      view.show("A", flat(), ground, []);
      view.fly({ ...level, pitch: -0.2 });
      expect(view.aloft).toBe(true);
      does();
      expect(view.eye[2]).toBeGreaterThan(100);

      // It rises to the north from the middle on, twice as high as far.
      const hillside = terrainBytes(5, 5, (index) => Math.max(Math.floor(index / 5) - 2, 0) * 256);
      view.show("B", flat(), hillside, []);
      view.fly({ ...level, pitch: -0.2 });
      expect([view.aloft, view.camera.pitch]).toEqual([false, -0.2]);
      does();
      expect(view.eye[2]).toBeGreaterThan(100);
    });

    it.each([96, 128, 256])(
      "stays as it is when it looks around from Home on a map of %i tiles",
      (tiles) => {
        const corners = tiles + 1;
        const large = terrainBytes(corners, corners, () => 0);
        view.show("A", flat({ columns: corners, rows: corners }), large, []);
        view.frameMap();
        const [distance, height] = [view.camera.distance, view.eye[2]];
        // The right button, and a mouse that has hardly moved.
        view.fly(view.camera);
        expect([view.aloft, view.camera.distance, view.eye[2]]).toEqual([
          false,
          expect.closeTo(distance, -1),
          expect.closeTo(height, -1),
        ]);
      },
    );

    it("rises no higher than it may, or than it is", () => {
      view.show("A", flat(), ground, []);
      view.fly({ ...level, z: 50_000 });
      expect(view.eye[2]).toBeCloseTo(20_000, 0);
      view.look({ ...view.camera, distance: 40_000, pitch: Math.PI / 2 });
      view.fly({ ...view.camera, z: 5000 });
      expect(view.eye[2]).toBeCloseTo(40_000, 0);
    });

    it("looks at the ground in the middle of the view from then on", () => {
      view.show("A", flat(), ground, []);
      // 200 over the ground, and down by an eighth of a turn.
      view.fly({ ...level, y: 200, z: 100, distance: 100 * Math.SQRT2, pitch: Math.PI / 4 });
      expect(view.aloft).toBe(false);
      expect([view.camera.x, view.camera.y, view.camera.z, view.camera.distance]).toEqual(
        [256, 300, 0, 200 * Math.SQRT2].map((each) => expect.closeTo(each, 0)),
      );
    });

    it("looks at a point in the air where there is no ground, and goes from there", () => {
      view.show("A", flat(), ground, []);
      view.fly(level);
      expect([view.aloft, view.camera]).toEqual([
        true,
        { ...level, y: expect.closeTo(256), z: expect.closeTo(100) },
      ]);
      // What it is moved over it looks down on again.
      view.frame({ left: 64, bottom: 32, right: 64, top: 32 });
      expect([view.aloft, view.camera.pitch > 0.5]).toEqual([false, true]);
    });

    it("is in the air when it looks at what is in front of the map", () => {
      view.show("A", flat(), ground, []);
      view.limited = false;
      view.fly({ x: 256, y: -700, z: 0, distance: 424, yaw: 0, pitch: Math.PI / 4 });
      expect(view.aloft).toBe(true);
    });

    it("sees the ground right before it, also where it may not look", () => {
      const camera = { left: 2000, bottom: 2000, right: 6000, top: 6000 };
      const large = flat({ columns: 65, rows: 65, bounds: { playable: camera, camera } });
      view.show(
        "A",
        large,
        terrainBytes(65, 65, () => 0),
        [],
      );
      // The eye is 64 over the ground, 900 further out than the camera may look.
      const pitch = 0.9;
      const [y, z] = [6900 + Math.cos(pitch), 64 - Math.sin(pitch)];
      view.fly({ x: 4096, y, z, distance: 1, yaw: 0, pitch });
      expect(view.eye).toEqual([4096, 6900, 64].map((each) => expect.closeTo(each, 1)));
      expect([view.aloft, view.over]).toEqual([true, expect.closeTo(0, 1)]);
      // What is nearer than -1 is cut away.
      const matrix = viewProjection(view.camera, 800, 600);
      const middle = [view.camera.x, view.camera.y, 0, 1] as const;
      const [, , depth = 0, away = 1] = vec4.transformMat4(vec4.create(), middle, matrix);
      expect(depth / away).toBeGreaterThan(-1);
    });

    it("stays over the ground, and within reach of the map", () => {
      view.show(
        "A",
        flat(),
        terrainBytes(5, 5, () => 300),
        [],
      );
      view.fly({ ...level, z: -5000 });
      expect(view.eye[2]).toBeCloseTo(364, 0);
      view.fly({ ...level, x: 90_000 });
      expect(view.eye[0]).toBeCloseTo(512 + 2048, 0);
    });
  });

  it("turns round the middle of what is chosen", () => {
    view.show("A", flat(), ground, [
      footman({ number: 1, x: 100, y: 0 }),
      footman({ number: 2, x: 300, y: 80 }),
    ]);
    vi.spyOn(view, "middleOf").mockImplementation(({ x, y }) => [x, y, 50]);
    expect(view.pivot).toBeNull();
    view.choose([1, 2]);
    expect(view.pivot).toEqual([200, 40, 50]);
  });

  it("turns round the regions or the camera chosen too", () => {
    const regions = [regionMark(), regionMark({ number: 2, left: 512, right: 1024, top: 100 })];
    const cameras = [cameraMark({ x: 100, y: 50, z: 30 })];
    view.show("A", flat({ regions, cameras }), ground, []);
    const round = (...marks: Mark[]) => {
      view.mark(marks);
      return view.pivot;
    };
    expect(round({ kind: "region", number: 1 })).toEqual([256, 256, 0]);
    // The middle of the box around both.
    const both = [1, 2].map((number) => ({ kind: "region", number }) as const);
    expect(round(...both)).toEqual([512, 256, 0]);
    expect(round({ kind: "camera", number: 1 })).toEqual([100, 50, 30]);
    expect(round()).toBeNull();
  });

  it("sees a thing that lies further out from further away", () => {
    const camera = { left: 0, bottom: 0, right: 100, top: 100 };
    view.show("A", flat({ bounds: { playable: camera, camera } }), ground, []);
    view.frame({ left: 3612, bottom: 50, right: 3612, top: 50 });
    expect(at()).toEqual([612, 50]);
    // The 3000 to it are half of what shows from side to side, in a view twice as wide as high.
    expect(view.camera.distance).toBeGreaterThan(3000 / 2 / Math.tan(Math.PI / 6));
  });

  it("sees all of what it is moved over, and one thing from near", () => {
    view.show("A", flat(), ground, []);
    view.frame({ left: 0, bottom: 0, right: 2000, top: 400 });
    expect(at()).toEqual([1000, 200]);
    expect(view.camera.distance).toBeGreaterThan(1000 / 2 / Math.tan(Math.PI / 6));
    const spot = { left: 64, bottom: 32, right: 64, top: 32 };
    view.frame(spot);
    expect([...at(), view.camera.distance]).toEqual([64, 32, 900]);
    view.move({ ...view.camera, distance: 300 });
    view.frame(spot);
    expect(view.camera.distance).toBe(300);
  });

  it.each([
    [1600, 900, 0],
    [1600, 900, 45],
    [720, 760, 0],
  ])(
    "shows the whole map with Home in a view of %i by %i, turned by %i",
    (width, height, turned) => {
      Object.assign(view.canvas, { width, height });
      Object.defineProperties(view.canvas, {
        clientWidth: { value: width },
        clientHeight: { value: height },
      });
      view.show(
        "A",
        flat({ columns: 97, rows: 97 }),
        terrainBytes(97, 97, () => 0),
        [],
      );
      view.move({ ...view.camera, yaw: (turned * Math.PI) / 180 });
      view.frameMap();
      const place = view.onCanvas();
      const { left = 0, bottom = 0, right = 0, top = 0 } = view.edges ?? {};
      const corners = [
        [left, bottom],
        [right, bottom],
        [right, top],
        [left, top],
      ];
      const seen = corners.map(([x = 0, y = 0]) => place(x, y, 0)?.map(Math.round) ?? []);
      expect(seen.filter(([x = -1, y = -1]) => x < 0 || y < 0 || x > width || y > height)).toEqual(
        [],
      );
      // And no further away than that takes, with some room.
      expect(
        seen.some(([x = 0, y = 0]) => Math.min(x, y, width - x, height - y) < height / 8),
      ).toBe(true);
    },
  );

  it("says when it moved", () => {
    view.show("A", flat(), ground, []);
    const before = moves;
    view.move({ ...view.camera, x: 1 });
    expect(moves).toBe(before + 1);
  });
});

describe("what is drawn", () => {
  it("is kept while the map is edited", () => {
    view.show("A", flat(), ground, [footman(), footman({ number: 2 })]);
    const moved = footman({ x: 9 });
    view.change(changed([moved]));
    expect(drawer().taken).toMatchObject([{ ground: null, cliffs: false, things: true }]);
    expect(view.things.get(1)).toBe(moved);

    view.setThings([moved]);
    expect(drawer().taken).toHaveLength(2);
    expect([...view.things.values()]).toEqual([moved]);
    expect(drawers).toHaveLength(1);
  });

  it("keeps what is loaded when the map has another size, but not in another mode or tileset", () => {
    view.show("A", flat(), ground, []);
    view.mark([{ kind: "region", number: 1 }]);
    const larger = terrainBytes(9, 9, () => 0);
    view.show("A", flat({ columns: 9, rows: 9 }), larger, []);
    expect(drawer().taken).toMatchObject([{ ground: "all", cliffs: true, things: true }]);
    expect(drawer().shown).toMatchObject({ terrain: { columns: 9 }, marked: [{ number: 1 }] });
    expect(drawers).toHaveLength(1);
    view.show("A", flat({ tileset: "I" }), ground, []);
    view.show("A", flat({ tileset: "I", mode: "sd" }), ground, []);
    expect(drawer().shown.marked).toEqual([{ kind: "region", number: 1 }]);
    view.show("B", flat({ tileset: "I", mode: "sd" }), ground, []);
    expect(drawers).toHaveLength(4);
    expect(drawer().shown.marked).toEqual([]);
  });

  it("is loaded anew when the map was read again, or has the water of other files", () => {
    const water = { texture: "Water", tint: -1 } as Scene["water"];
    const lights = { sky: "" } as Scene["lights"];
    view.show("A", flat({ water, lights }), ground, []);
    view.mark([{ kind: "region", number: 1 }]);
    view.move({ ...view.camera, x: 40 });
    view.show("A", flat({ water: { ...water }, lights: { ...lights } }), ground, []);
    expect(drawers).toHaveLength(1);
    const lava = { ...water, texture: "Lava" };
    view.show("A", flat({ water: lava, lights }), ground, []);
    expect(drawers).toHaveLength(2);
    view.show("A", flat({ water: lava, lights }), ground, [], true);
    expect(drawers).toHaveLength(3);
    expect(drawer().shown.marked).toEqual([{ kind: "region", number: 1 }]);
    expect(at()).toEqual([40, 256]);
  });

  it("gets another look of its water with all that is loaded kept", () => {
    const water = { texture: "Water", tint: -1, hd: null } as Scene["water"];
    view.show("A", flat({ water }), ground, []);
    const hd = { minOpacity: 0.5 } as NonNullable<Scene["water"]["hd"]>;
    for (const look of [{ tint: 0xff0000ff }, { hd }, { lit: true }]) {
      view.show("A", flat({ water: { ...water, ...look } }), ground, []);
      expect(drawer().shown.scene.water).toMatchObject(look);
    }
    expect(drawers).toHaveLength(1);
  });

  it("gets another light with all that is loaded kept", () => {
    const [noon, evening] = ["noon", "evening"].map((sky) => ({ sky }) as Scene["lights"]);
    if (!noon || !evening) return;
    view.show("A", flat({ lights: noon }), ground, [], false, evening);
    expect([drawer().shown.scene.lights, drawer().shown.lights]).toEqual([noon, evening]);
    view.light(evening, noon);
    expect([view.scene?.lights, drawer().shown.lights]).toEqual([evening, noon]);
    expect(drawer().told).toEqual(["lights"]);
    // The whole scene anew has it at once, too.
    view.show("A", flat({ lights: noon }), ground, []);
    expect([drawers.length, drawer().told, drawer().shown.lights]).toEqual([
      1,
      ["lights", "lights"],
      null,
    ]);
  });

  it("is the same after the graphics context was lost, with every change since the map was opened", () => {
    const scene = flat();
    const layers = { ...allLayers, water: false };
    view.show("A", scene, ground, [footman()]);
    view.change(changed([footman({ x: 9 })]));
    view.layers = layers;
    view.choose([1]);
    view.mark([{ kind: "region", number: 3 }]);
    view.outline([[[0, 0]]]);
    view.showGhosts([footman({ x: 5 })]);
    view.move({ ...view.camera, x: 40 });

    lost.now = true;
    view.canvas.dispatchEvent(new Event("webglcontextlost", { cancelable: true }));
    expect(drawer().told.at(-1)).toBe("gone");
    lost.now = false;
    view.canvas.dispatchEvent(new Event("webglcontextrestored"));

    expect(drawers).toHaveLength(2);
    expect(drawer().shown).toMatchObject({
      scene,
      layers,
      chosen: [1],
      marked: [{ kind: "region", number: 3 }],
      outlines: [[[0, 0]]],
      ghosts: [{ x: 5 }],
    });
    expect(drawer().shown.things.get(1)?.x).toBe(9);
    expect(drawer().near).toEqual([40, 256]);
  });

  it("is nothing while it rests, also once the graphics context is back, and then as it was", () => {
    view.show("A", flat(), ground, [footman()]);
    lost.now = true;
    view.canvas.dispatchEvent(new Event("webglcontextlost", { cancelable: true }));
    view.rests = true;
    lost.now = false;
    view.canvas.dispatchEvent(new Event("webglcontextrestored"));
    view.choose([1]);
    view.show("A", flat({ mode: "sd" }), ground, [footman()]);
    expect([drawers.length, view.map]).toEqual([1, "A"]);
    view.rests = false;
    expect([drawers.length, drawer().shown.chosen]).toEqual([2, [1]]);
  });

  it("has the layers chosen before the map was there", () => {
    const layers = { ...allLayers, grid: "large" } as const;
    view.layers = layers;
    view.show("A", flat(), ground, []);
    expect(drawer().shown.layers).toBe(layers);
  });

  it("keeps the pathing in another mode, but not in another map", () => {
    const pathing = new ArrayBuffer(8 + 1);
    new DataView(pathing).setInt32(0, 1, true);
    new DataView(pathing).setInt32(4, 1, true);
    view.show("A", flat(), ground, []);
    view.setPathing(pathing);
    expect(drawer().told).toEqual(["pathing"]);
    const { pathing: cells } = drawer().shown;
    view.show("A", flat({ mode: "sd" }), ground, []);
    expect(drawer().shown.pathing).toBe(cells);
    view.show("B", flat(), ground, []);
    expect(drawer().shown.pathing).toBeNull();
  });

  it("is nothing for a map without terrain, or once cleared", () => {
    view.show("A", flat({ columns: 0, rows: 0 }), new ArrayBuffer(16), []);
    expect(drawers).toHaveLength(0);
    view.show("B", flat(), ground, []);
    view.clear();
    expect(drawer().told).toEqual(["gone"]);
    expect([view.map, view.edges]).toEqual(["", null]);
  });
});

describe("in a page", () => {
  const frame = () => new Promise((resolve) => requestAnimationFrame(resolve));
  afterEach(() => {
    vi.unstubAllGlobals();
    vi.useRealTimers();
    loads.now = false;
  });

  it("has a card whose context is lost start on nothing", () => {
    vi.mocked(startPrograms).mockClear();
    lost.now = true;
    view.prepare("sd");
    expect(startPrograms).not.toHaveBeenCalled();
    lost.now = false;
    view.prepare("sd");
    expect(startPrograms).toHaveBeenCalledOnce();
  });

  it("has all loaded only once what took the place of the one that loaded has it too", async () => {
    await view.allLoaded();
    view.show("A", flat(), ground, []);
    const all = vi.fn();
    void view.allLoaded().then(all);
    const before = drawer();
    view.show("A", flat({ mode: "sd" }), ground, []);
    before.arrive();
    await new Promise((done) => setTimeout(done));
    expect(all).not.toHaveBeenCalled();
    drawer().arrive();
    await vi.waitFor(() => expect(all).toHaveBeenCalledOnce());
  });

  it("has no picture of no pixels", async () => {
    view.show("A", flat(), ground, []);
    const drawn = vi.spyOn(drawer() as unknown as { picture(): null }, "picture");
    await view.picture(0);
    expect(drawn).not.toHaveBeenCalled();
    await view.picture(1);
    expect(drawn).toHaveBeenCalledOnce();
  });

  it("has the card start on the shaders of a mode before there is a map in it", () => {
    view.prepare("de");
    view.prepare("sd");
    expect(vi.mocked(startPrograms).mock.calls).toEqual([
      [gl, true],
      [gl, false],
    ]);
    expect(drawers).toHaveLength(0);
  });

  it("draws less often while a map loads, but at once when the camera moves", () => {
    vi.useFakeTimers({ toFake: ["requestAnimationFrame", "cancelAnimationFrame", "performance"] });
    const drawnAfter = (milliseconds: number) => {
      const { asks, frames } = drawer();
      asks.redraw();
      vi.advanceTimersByTime(milliseconds);
      return drawer().frames - frames;
    };
    loads.now = true;
    view.attach(document.createElement("div"));
    view.show("A", flat(), ground, []);
    expect(drawnAfter(20)).toBe(1);
    expect(drawnAfter(100)).toBe(0);
    expect(drawnAfter(60)).toBe(1);
    view.move({ ...view.camera, x: 1 });
    expect(drawnAfter(20)).toBe(1);
    loads.now = false;
    expect(drawnAfter(20)).toBe(1);
  });

  it("draws all the time while somebody hears how many frames it draws, and only then", () => {
    vi.useFakeTimers({ toFake: ["requestAnimationFrame", "cancelAnimationFrame", "performance"] });
    const rates: number[] = [];
    view.attach(document.createElement("div"));
    view.show("A", flat(), ground, []);
    view.heard = (rate) => rates.push(rate);
    vi.advanceTimersByTime(1100);
    expect(rates).toEqual([expect.closeTo(62, -1), expect.closeTo(62, -1)]);
    view.heard = null;
    vi.advanceTimersByTime(20);
    const { frames } = drawer();
    vi.advanceTimersByTime(1000);
    expect([rates.length, drawer().frames]).toEqual([2, frames]);
  });

  it("reads files as the scene has them, or Classic's, and none any more once it is gone", async () => {
    const read = vi.fn(async () => null);
    view = new MapView({
      read,
      moved: () => {},
      lost: () => {},
      changed: () => {},
      touchpad: () => false,
      flySpeed: () => 1000,
      setFlySpeed: () => {},
    });
    view.canvas.getContext = (() => gl) as never;
    view.show("A", flat(), ground, []);
    const use = () => 1;
    await drawer().asks.read("A.blp", use, { side: 256 });
    await drawer().asks.read("A.mdx", use, { classic: true });
    const calls = read.mock.calls as unknown as [string, Scene, () => 1, { signal: AbortSignal }][];
    expect(calls.map(([path, { mode, tileset }]) => [path, mode, tileset])).toEqual([
      ["A.blp", "de", "L"],
      ["A.mdx", "sd", "L"],
    ]);
    expect(calls[0]?.[3]).toMatchObject({ side: 256, signal: { aborted: false } });
    view.clear();
    expect(calls[0]?.[3].signal.aborted).toBe(true);
  });

  it("reads no more of a texture than it may have, and is loaded anew when that is another length", async () => {
    const read = vi.fn(async (_path: string, _scene: unknown, _use: unknown, how: unknown) => how);
    Object.assign(host, { read });
    view.show("A", flat(), ground, []);
    view.choose([1]);
    const reads = async () => {
      const { asks } = drawer();
      for (const how of [{ side: 256 }, { later: true }, {}])
        await asks.read("A.dds", () => 1, how);
      return read.mock.calls.splice(0).map(([, , , how]) => (how as { side?: number }).side);
    };
    expect(await reads()).toEqual([256, undefined, undefined]);
    view.textureSide = 1024;
    expect([drawers.length, drawers[0]?.told.at(-1), drawer().shown.chosen]).toEqual([
      2,
      "gone",
      [1],
    ]);
    expect(await reads()).toEqual([256, 1024, undefined]);
    view.textureSide = 1024;
    expect(drawers).toHaveLength(2);
    view.textureSide = null;
    expect(await reads()).toEqual([256, undefined, undefined]);
  });

  it("knows the files it can be made of, and no longer those of another mode", async () => {
    view.show("A", flat(), ground, []);
    await drawer().asks.read("Dirt_diffuse.dds", () => 1);
    expect(view.shows("dirt_diffuse.dds")).toBe(true);
    view.show("A", flat({ mode: "sd" }), ground, []);
    await drawer().asks.read("Dirt.blp", () => 1);
    expect([view.shows("Dirt_diffuse.dds"), view.shows("Dirt.blp")]).toEqual([false, true]);
  });

  it("is as sharp as the screen, also once the window is on one of another scale", () => {
    const moveTo = fakeScreen();
    vi.spyOn(view.canvas, "clientWidth", "get").mockReturnValue(300);
    vi.spyOn(view.canvas, "clientHeight", "get").mockReturnValue(200);
    view.attach(document.createElement("div"));
    expect([view.canvas.width, view.canvas.height]).toEqual([300, 200]);
    moveTo(1.5);
    expect([view.canvas.width, view.canvas.height]).toEqual([450, 300]);
  });

  it("draws only while the page shows, and keeps what it has loaded", async () => {
    const holder = document.createElement("div");
    view.show("A", flat(), ground, []);
    await frame();
    expect(drawer().frames).toBe(0);

    const leave = view.attach(holder);
    await frame();
    expect(holder.contains(view.canvas)).toBe(true);
    const { frames } = drawer();
    expect(frames).toBeGreaterThan(0);

    leave();
    view.move({ ...view.camera, x: 1 });
    await frame();
    expect(holder.contains(view.canvas)).toBe(false);
    expect(drawer().frames).toBe(frames);

    view.attach(holder);
    await frame();
    expect(drawers).toHaveLength(1);
    expect(drawer().frames).toBeGreaterThan(frames);
  });
});

describe("what is under the mouse", () => {
  const region = regionMark();
  const camera = cameraMark({ x: 256, y: 256 });
  const middle = { clientX: 150, clientY: 75 };
  const show = (things: PlacedThing[] = []) =>
    view.show("A", flat({ regions: [region], cameras: [camera] }), ground, things);

  beforeEach(() => {
    view.canvas.getBoundingClientRect = () => new DOMRect(0, 0, 300, 150);
    Object.defineProperties(view.canvas, {
      clientWidth: { value: 300 },
      clientHeight: { value: 150 },
    });
  });

  it("is a thing by its number, the camera and region there, and the ground", () => {
    const things = [footman(), footman({ number: 2 })];
    show(things);
    under.number = 2;
    const found = view.under(middle);
    expect(found?.thing).toBe(things[1]);
    expect([found?.camera, found?.region]).toEqual([camera, region]);
    expect(found?.ground?.map((each) => Math.round(each) + 0)).toEqual([256, 256, 0]);
  });

  it("is where the map is seen there", () => {
    show();
    const at = { clientX: 140, clientY: 80 };
    const [x = 0, y = 0, z = 0] = view.groundUnder(at) ?? [];
    const place = view.onCanvas();
    expect(place(x, y, z)?.map((each) => Math.round(each))).toEqual([140, 80]);
    // Behind the camera, which looks north from the south.
    expect(place(256, -9000, 0)).toBeNull();
  });

  it.each([0, 38.4, 166.4])("is a region where its border shows on water %d deep", (deep) => {
    const harbour = regionMark({ left: 128, bottom: 128, right: 384, top: 384 });
    const bed = terrainBytes(
      5,
      5,
      () => -deep,
      () => 0,
    );
    view.show("A", flat({ regions: [harbour] }), bed, []);
    // The middle of its upper border, as it is painted on the water.
    const [clientX = 0, clientY = 0] = view.onCanvas()(256, 376, 0) ?? [];
    expect(view.under({ clientX, clientY })?.region).toBe(harbour);
    // Without the water it is painted on the bed.
    view.layers = { ...allLayers, water: false };
    const [x = 0, y = 0] = view.onCanvas()(256, 376, -deep) ?? [];
    expect(view.under({ clientX: x, clientY: y })?.region).toBe(harbour);
  });

  it.each([0, 100, 200, 300, 2000])(
    "is a camera where its cross is drawn, %d over the ground",
    (z) => {
      const high = cameraMark({ x: 256, y: 256, z });
      view.show("A", flat({ cameras: [cameraMark({ number: 2 }), high] }), ground, []);
      // From further away the last one is in view too.
      view.move({ ...view.camera, distance: 5000 });
      const [clientX = 0, clientY = 0] = view.onCanvas()(...view.crossOf(high)) ?? [];
      expect(view.crossOf(high)).toEqual([256, 256, z]);
      expect(view.under({ clientX, clientY })?.camera).toBe(high);
      expect(view.cameraUnder({ clientX, clientY: clientY + 30 })).toBeNull();
    },
  );

  it("is no camera that a hill hides, but one that lies in the ground", () => {
    // A ridge from west to east.
    const ridge = terrainBytes(5, 5, (index) => (Math.floor(index / 5) === 2 ? 600 : 0));
    const cameras = [
      cameraMark({ number: 1, x: 256, y: 480 }),
      cameraMark({ number: 2, x: 32, y: 32, z: -40 }),
    ];
    view.show("A", flat({ cameras }), ridge, []);
    const found = () =>
      cameras.map((camera) => {
        const [clientX = 0, clientY = 0] = view.onCanvas()(...view.crossOf(camera)) ?? [];
        return view.cameraUnder({ clientX, clientY })?.number;
      });
    const low = { ...view.camera, y: 0, distance: 3000, yaw: 0, pitch: 0.4 };
    view.move(low);
    expect(found()).toEqual([undefined, 2]);
    view.move({ ...low, pitch: 1.5 });
    expect(found()).toEqual([1, 2]);
  });

  it("is no region or camera that does not show", () => {
    show();
    view.layers = { ...allLayers, regions: false, cameras: false };
    expect(view.under(middle)).toMatchObject({ thing: null, camera: null, region: null });
  });

  it("is nothing with no map, or without 3D", () => {
    expect(view.under(middle)).toBeNull();
    view = new MapView({
      read: async () => null,
      moved: () => {},
      lost: () => {},
      changed: () => {},
      touchpad: () => false,
      flySpeed: () => 1000,
      setFlySpeed: () => {},
    });
    view.canvas.getContext = () => null;
    show();
    expect([view.graphics, view.under(middle)]).toEqual(["none", null]);
  });
});
