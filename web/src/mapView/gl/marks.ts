/**
 * Regions and cameras as lines on the map: a region's edges in its colour, laid on the ground; a camera as a cross on
 * the point it looks at and a line toward where it stands (its rotation and angle of attack, in degrees, as the game
 * keeps them). The selected one is drawn white. The playable area's and the camera bounds' outlines lie on the ground
 * too.
 */

import type { mat4 } from "gl-matrix";
import type { CameraMark, MapBounds, MapRect, RegionMark } from "../../bridge/index.ts";
import { groundAt, type Terrain } from "../terrain.ts";
import { canvasGlsl } from "./canvas.ts";
import { rgb } from "./color.ts";
import { program } from "./program.ts";

const vertex = `#version 300 es
precision highp float;
layout(location = 0) in vec3 position;
layout(location = 1) in vec3 color;
uniform mat4 viewProjection;
out vec3 vColor;
void main() {
  vColor = color;
  gl_Position = viewProjection * vec4(position, 1.0);
}`;

const fragment = `#version 300 es
precision highp float;
in vec3 vColor;
out vec4 color;
${canvasGlsl}
void main() {
  color = vec4(onCanvas(vColor), 1.0);
}`;

/** How far apart a region's edge follows the ground, and how high above it. */
const step = 32;
const lift = 6;
const playableColor: [number, number, number] = [1, 0.55, 0.1];
const cameraBoundsColor: [number, number, number] = [0.25, 0.75, 1];

export class MarksLayer {
  private readonly program: WebGLProgram;
  private readonly vao: WebGLVertexArrayObject;
  private readonly buffer: WebGLBuffer;
  private readonly viewProjection: WebGLUniformLocation | null;
  private regionCount = 0;
  private cameraCount = 0;
  private boundsCount = 0;
  private selected: string | null = null;

  constructor(
    private readonly gl: WebGL2RenderingContext,
    private readonly terrain: Terrain,
    private readonly regions: readonly RegionMark[],
    private readonly cameras: readonly CameraMark[],
    /** The playable area and the camera bounds; null for those of a map without its info. */
    private readonly bounds: MapBounds | null,
  ) {
    this.program = program(gl, vertex, fragment);
    this.viewProjection = gl.getUniformLocation(this.program, "viewProjection");
    this.vao = gl.createVertexArray();
    this.buffer = gl.createBuffer();
    gl.bindVertexArray(this.vao);
    gl.bindBuffer(gl.ARRAY_BUFFER, this.buffer);
    gl.enableVertexAttribArray(0);
    gl.vertexAttribPointer(0, 3, gl.FLOAT, false, 24, 0);
    gl.enableVertexAttribArray(1);
    gl.vertexAttribPointer(1, 3, gl.FLOAT, false, 24, 12);
    gl.bindVertexArray(null);
    this.select(null);
  }

  /** Draws the mark whose trigger name is `ref` white, the others in their own colours. */
  select(ref: string | null): void {
    this.selected = ref;
    this.build();
  }

  private build(): void {
    const ref = this.selected;
    const lines: number[] = [];
    const push = (x: number, y: number, z: number, color: [number, number, number]) =>
      lines.push(x, y, z, ...color);
    const on = (x: number, y: number) => groundAt(this.terrain, x, y) + lift;
    // A loop's edges, following the ground.
    const loop = (corners: readonly [number, number][], color: [number, number, number]) => {
      corners.forEach(([x0, y0], index) => {
        const [x1, y1] = corners[(index + 1) % corners.length] ?? [x0, y0];
        const steps = Math.max(1, Math.ceil(Math.hypot(x1 - x0, y1 - y0) / step));
        for (let i = 0; i < steps; i++) {
          const a = i / steps;
          const b = (i + 1) / steps;
          const xa = x0 + (x1 - x0) * a;
          const ya = y0 + (y1 - y0) * a;
          const xb = x0 + (x1 - x0) * b;
          const yb = y0 + (y1 - y0) * b;
          push(xa, ya, on(xa, ya), color);
          push(xb, yb, on(xb, yb), color);
        }
      });
    };
    const outlineOf = (rect: MapRect, color: [number, number, number]) =>
      loop(
        [
          [rect.left, rect.bottom],
          [rect.right, rect.bottom],
          [rect.right, rect.top],
          [rect.left, rect.top],
        ],
        color,
      );
    for (const region of this.regions) {
      const color: [number, number, number] = region.ref === ref ? [1, 1, 1] : rgb(region.color);
      outlineOf(region, color);
    }
    this.regionCount = lines.length / 6;
    for (const camera of this.cameras) {
      const color: [number, number, number] = camera.ref === ref ? [1, 1, 1] : [0.95, 0.85, 0.3];
      const z = on(camera.x, camera.y) + camera.z;
      const size = 48;
      push(camera.x - size, camera.y, z, color);
      push(camera.x + size, camera.y, z, color);
      push(camera.x, camera.y - size, z, color);
      push(camera.x, camera.y + size, z, color);
      const yaw = (camera.rotation * Math.PI) / 180;
      const pitch = (camera.angleOfAttack * Math.PI) / 180;
      // The eye stands back from the target along the camera's view: the way it looks, reversed.
      const back = Math.min(camera.distance, 2000);
      push(camera.x, camera.y, z, color);
      push(
        camera.x - Math.cos(yaw) * Math.cos(pitch) * back,
        camera.y - Math.sin(yaw) * Math.cos(pitch) * back,
        z - Math.sin(pitch) * back,
        color,
      );
    }
    this.cameraCount = lines.length / 6 - this.regionCount;
    if (this.bounds) {
      outlineOf(this.bounds.playable, playableColor);
      outlineOf(this.bounds.camera, cameraBoundsColor);
    }
    this.boundsCount = lines.length / 6 - this.regionCount - this.cameraCount;
    const { gl } = this;
    gl.bindBuffer(gl.ARRAY_BUFFER, this.buffer);
    gl.bufferData(gl.ARRAY_BUFFER, new Float32Array(lines), gl.DYNAMIC_DRAW);
  }

  draw(viewProjection: mat4, regions: boolean, cameras: boolean, bounds: boolean): void {
    const { gl } = this;
    if (
      (!regions || this.regionCount === 0) &&
      (!cameras || this.cameraCount === 0) &&
      (!bounds || this.boundsCount === 0)
    )
      return;
    gl.useProgram(this.program);
    gl.uniformMatrix4fv(this.viewProjection, false, viewProjection);
    gl.disable(gl.BLEND);
    gl.bindVertexArray(this.vao);
    if (regions) gl.drawArrays(gl.LINES, 0, this.regionCount);
    if (cameras) gl.drawArrays(gl.LINES, this.regionCount, this.cameraCount);
    if (bounds) gl.drawArrays(gl.LINES, this.regionCount + this.cameraCount, this.boundsCount);
    gl.bindVertexArray(null);
  }

  dispose(): void {
    this.gl.deleteBuffer(this.buffer);
    this.gl.deleteVertexArray(this.vao);
    this.gl.deleteProgram(this.program);
  }
}
