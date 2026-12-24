/**
 * What the editor draws on the ground: a region's edges in its colour; a camera as a cross on the point it looks at and a line
 * toward where it stands (its rotation and angle of attack, in degrees, as the game keeps them); the one of them that is
 * chosen in white; the edges of the playable area and of the camera's bounds; a green ring round each chosen thing, as World
 * Editor draws it; and in white what a brush covers.
 */
import type { mat4 } from "gl-matrix";
import type { CameraMark, MapRect } from "../../bridge/index.ts";
import type { Mark, Outline, Shown } from "../shown.ts";
import { groundAt, surfaceAt, type Terrain } from "../terrain.ts";
import { rgb } from "./color.ts";
import { Corners, FlatPass, type Rgb } from "./flat.ts";

/** How far apart a line follows the ground, and how high above it. */
const step = 32;
const lift = 6;
/** How many sides a ring has. */
const sides = 40;

const colors = {
  chosen: [1, 1, 1],
  camera: [0.95, 0.85, 0.3],
  playable: [1, 0.55, 0.1],
  cameraBounds: [0.25, 0.75, 1],
  ring: [0.1, 1, 0.1],
} satisfies Record<string, Rgb>;

/** A ring on the ground, and how far it is from its middle. */
export type Ring = { x: number; y: number; radius: number };

/** What is drawn of the marks. */
type Part = "regions" | "cameras" | "bounds";

export class MarksLayer {
  private readonly pass: FlatPass<Part | "outlines" | "rings">;

  constructor(gl: WebGL2RenderingContext) {
    this.pass = new FlatPass(gl);
  }

  /** Draws a map's regions, cameras and bounds, in place of those it drew. */
  mark({ scene, terrain, marked }: Pick<Shown, "scene" | "terrain" | "marked">): void {
    const isMarked = (kind: Mark["kind"], number: number) =>
      marked?.kind === kind && marked.number === number;
    const regions = new Corners();
    for (const region of scene.regions) {
      const own = isMarked("region", region.number) ? colors.chosen : rgb(region.color);
      addLoop(regions, terrain, edgesOf(region), own);
    }
    this.pass.set("regions", regions);

    const cameras = new Corners();
    for (const camera of scene.cameras) {
      const own = isMarked("camera", camera.number) ? colors.chosen : colors.camera;
      addCamera(cameras, terrain, camera, own);
    }
    this.pass.set("cameras", cameras);

    const bounds = new Corners();
    if (scene.bounds) {
      addLoop(bounds, terrain, edgesOf(scene.bounds.playable), colors.playable);
      addLoop(bounds, terrain, edgesOf(scene.bounds.camera), colors.cameraBounds);
    }
    this.pass.set("bounds", bounds);
  }

  /** Draws these lines, in place of those it drew. */
  outline(outlines: readonly Outline[], terrain: Terrain): void {
    const corners = new Corners();
    for (const outline of outlines) addLoop(corners, terrain, outline, colors.chosen);
    this.pass.set("outlines", corners);
  }

  /** Draws these rings, in place of those it drew. */
  ring(rings: readonly Ring[], terrain: Terrain): void {
    const corners = new Corners();
    for (const ring of rings) addRing(corners, terrain, ring);
    this.pass.set("rings", corners);
  }

  draw(viewProjection: mat4, shown: Record<Part, boolean>): void {
    const parts = (["regions", "cameras", "bounds"] as const).filter((part) => shown[part]);
    this.pass.draw(viewProjection, [...parts, "outlines"]);
    this.pass.draw(viewProjection, ["rings"], "triangles");
  }

  dispose(): void {
    this.pass.dispose();
  }
}

const edgesOf = ({ left, bottom, right, top }: MapRect): Outline => [
  [left, bottom],
  [right, bottom],
  [right, top],
  [left, top],
];

/** The lines from each point to the next and back to the first, along the ground. */
export function addLoop(to: Corners, terrain: Terrain, points: Outline, color: Rgb): void {
  points.forEach(([fromX, fromY], index) => {
    const [toX, toY] = points[(index + 1) % points.length] ?? [fromX, fromY];
    const steps = Math.max(1, Math.ceil(Math.hypot(toX - fromX, toY - fromY) / step));
    const add = (share: number) => {
      const [x, y] = [fromX + (toX - fromX) * share, fromY + (toY - fromY) * share];
      to.add(x, y, surfaceAt(terrain, x, y) + lift, color);
    };
    for (let at = 0; at < steps; at++) {
      add(at / steps);
      add((at + 1) / steps);
    }
  });
}

function addCamera(to: Corners, terrain: Terrain, camera: CameraMark, color: Rgb): void {
  const { x, y } = camera;
  const z = groundAt(terrain, x, y) + lift + camera.z;
  const size = 48;
  to.add(x - size, y, z, color);
  to.add(x + size, y, z, color);
  to.add(x, y - size, z, color);
  to.add(x, y + size, z, color);
  const yaw = (camera.rotation * Math.PI) / 180;
  const pitch = (camera.angleOfAttack * Math.PI) / 180;
  // The eye stands back from the target along the camera's view: the way it looks, reversed.
  const back = Math.min(camera.distance, 2000);
  to.add(x, y, z, color);
  to.add(
    x - Math.cos(yaw) * Math.cos(pitch) * back,
    y - Math.sin(yaw) * Math.cos(pitch) * back,
    z - Math.sin(pitch) * back,
    color,
  );
}

/** A ring's triangles, each corner on the ground or the water beneath it. A wide ring has a wider band, so it is not a hair. */
export function addRing(to: Corners, terrain: Terrain, { x, y, radius }: Ring): void {
  const width = Math.max(4, radius * 0.07);
  const add = (side: number, far: number) => {
    const angle = (side / sides) * Math.PI * 2;
    const [cornerX, cornerY] = [x + Math.cos(angle) * far, y + Math.sin(angle) * far];
    to.add(cornerX, cornerY, surfaceAt(terrain, cornerX, cornerY) + lift, colors.ring);
  };
  for (let side = 0; side < sides; side++) {
    add(side, radius - width);
    add(side, radius);
    add(side + 1, radius);
    add(side, radius - width);
    add(side + 1, radius);
    add(side + 1, radius - width);
  }
}
