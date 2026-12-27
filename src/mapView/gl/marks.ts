/**
 * The lines the editor draws on the ground: a camera as a cross on the point it looks at and a
 * line toward where it stands (its rotation and angle of attack, in degrees, as the game keeps them); those of them that are
 * chosen in white; the edges of the playable area and of the camera's bounds; and in white what a brush covers.
 */
import type { mat4 } from "gl-matrix";
import { type CameraMark, groundRules, type MapRect } from "../../bridge/index.ts";
import type { Outline, Shown } from "../shown.ts";
import { drawnAt, groundAt, type Terrain } from "../terrain.ts";
import type { Rgb } from "./color.ts";
import { Corners, FlatPass } from "./flat.ts";

/** How high above the ground a line is. */
const lift = 6;

const { tileSize } = groundRules;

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

/** The lines from each point to the next and back to the first, along what shows of the map, as it is drawn. */
export function addLoop(to: Corners, land: Land, points: Outline, color: Rgb): void {
  points.forEach((from, index) => {
    const next = points[(index + 1) % points.length] ?? from;
    const places = bends(land.terrain, from, next).map((share): [number, number] => [
      from[0] + (next[0] - from[0]) * share,
      from[1] + (next[1] - from[1]) * share,
    ]);
    const add = ([x, y]: Outline[number]) =>
      to.add(x, y, drawnAt(land.terrain, x, y, land.layers.water) + lift, color);
    for (const [at, place] of places.slice(0, -1).entries()) {
      add(place);
      add(places[at + 1] ?? place);
    }
  });
}

/**
 * How far along a line, from 0 to 1, it can bend with the ground: its two ends, and where it crosses an edge of a tile or the one
 * between a tile's two triangles.
 */
function bends(terrain: Terrain, from: Outline[number], to: Outline[number]): number[] {
  const { left, bottom, columns, rows } = terrain;
  const inTiles = ([x, y]: Outline[number]) => [(x - left) / tileSize, (y - bottom) / tileSize];
  const [[u = 0, v = 0], [toU = 0, toV = 0]] = [inTiles(from), inTiles(to)];
  const shares = [0, 1];
  // Off the map nothing bends, so of a line that goes far out only what is near it counts.
  const cross = (start: number, end: number, last: number) => {
    const [low, high] = [Math.max(Math.min(start, end), 0), Math.min(Math.max(start, end), last)];
    for (let line = Math.ceil(low); line <= high && start !== end; line++)
      shares.push((line - start) / (end - start));
  };
  cross(u, toU, columns - 1);
  cross(v, toV, rows - 1);
  cross(u + v, toU + toV, columns + rows - 2);
  return [...new Set(shares)].sort((a, b) => a - b);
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
