/**
 * The lines the editor draws on the ground: a camera as a cross on the point it looks at and a
 * line toward where it stands (its rotation and angle of attack, in degrees, as the game keeps them); those of them that are
 * chosen in white; the edges of the playable area and of the camera's bounds; and in white what a brush covers.
 */
import type { mat4 } from "gl-matrix";
import type { CameraMark, MapRect } from "../../bridge/index.ts";
import { heightAt, type Outline, type Shown } from "../shown.ts";
import { groundAt, type Terrain } from "../terrain.ts";
import type { Rgb } from "./color.ts";
import { Corners, FlatPass } from "./flat.ts";

/** How far apart a line follows the ground, and how high above it. */
const step = 32;
const lift = 6;

const colors = {
  chosen: [1, 1, 1],
  camera: [0.95, 0.85, 0.3],
  playable: [1, 0.55, 0.1],
  cameraBounds: [0.25, 0.75, 1],
} satisfies Record<string, Rgb>;

/** What lines lie on: the ground, or the water over it while that shows. */
type Land = Pick<Shown, "terrain" | "layers">;

/** What is drawn of the marks. */
type Part = "cameras" | "bounds";

export class MarksLayer {
  private readonly pass: FlatPass<Part | "outlines">;

  constructor(gl: WebGL2RenderingContext) {
    this.pass = new FlatPass(gl);
  }

  /** Draws a map's cameras and bounds, in place of those it drew. */
  mark(shown: Land & Pick<Shown, "scene" | "marked">): void {
    const { scene, terrain, marked } = shown;
    const isMarked = ({ number }: CameraMark) =>
      marked.some((mark) => mark.kind === "camera" && mark.number === number);
    const cameras = new Corners();
    for (const camera of scene.cameras) {
      const own = isMarked(camera) ? colors.chosen : colors.camera;
      addCamera(cameras, terrain, camera, own);
    }
    this.pass.set("cameras", cameras);

    const bounds = new Corners();
    if (scene.bounds) {
      addLoop(bounds, shown, edgesOf(scene.bounds.playable), colors.playable);
      addLoop(bounds, shown, edgesOf(scene.bounds.camera), colors.cameraBounds);
    }
    this.pass.set("bounds", bounds);
  }

  /** Draws the outlines, in place of those it drew. */
  outline(shown: Land & Pick<Shown, "outlines">): void {
    const corners = new Corners();
    for (const outline of shown.outlines) addLoop(corners, shown, outline, colors.chosen);
    this.pass.set("outlines", corners);
  }

  draw(viewProjection: mat4, shown: Record<Part, boolean>): void {
    const parts = (["cameras", "bounds"] as const).filter((part) => shown[part]);
    this.pass.draw(viewProjection, [...parts, "outlines"]);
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

/** The lines from each point to the next and back to the first, along what shows of the map. */
export function addLoop(to: Corners, land: Land, points: Outline, color: Rgb): void {
  points.forEach(([fromX, fromY], index) => {
    const [toX, toY] = points[(index + 1) % points.length] ?? [fromX, fromY];
    const steps = Math.max(1, Math.ceil(Math.hypot(toX - fromX, toY - fromY) / step));
    const add = (share: number) => {
      const [x, y] = [fromX + (toX - fromX) * share, fromY + (toY - fromY) * share];
      to.add(x, y, heightAt(land, x, y) + lift, color);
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
