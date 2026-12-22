/**
 * The selection: a green ring on the ground round each selected thing, as World Editor draws it, sized by its model.
 * All the rings are one buffer of triangles, so a selection of thousands is still one draw.
 */
import type { mat4 } from "gl-matrix";
import { program } from "./program.ts";

const sides = 40;
/** How far above the ground a ring lies. */
const lift = 5;

/**
 * A ring of `radius` round `x`, `y` as triangles (three numbers a corner), each corner at the height `on` gives for it.
 * The band widens with the ring, so a large one is not a hair.
 */
export function ringTriangles(
  x: number,
  y: number,
  radius: number,
  on: (x: number, y: number) => number,
  out: number[] = [],
): number[] {
  const width = Math.max(4, radius * 0.07);
  const corner = (side: number, r: number) => {
    const angle = (side / sides) * Math.PI * 2;
    const cx = x + Math.cos(angle) * r;
    const cy = y + Math.sin(angle) * r;
    out.push(cx, cy, on(cx, cy) + lift);
  };
  for (let side = 0; side < sides; side++) {
    corner(side, radius - width);
    corner(side, radius);
    corner(side + 1, radius);
    corner(side, radius - width);
    corner(side + 1, radius);
    corner(side + 1, radius - width);
  }
  return out;
}

const vertex = `#version 300 es
precision highp float;
layout(location = 0) in vec3 position;
uniform mat4 viewProjection;
void main() {
  gl_Position = viewProjection * vec4(position, 1.0);
}`;

const fragment = `#version 300 es
precision highp float;
out vec4 color;
void main() {
  color = vec4(0.1, 1.0, 0.1, 1.0);
}`;

export class RingLayer {
  private readonly program: WebGLProgram;
  private readonly vao: WebGLVertexArrayObject;
  private readonly buffer: WebGLBuffer;
  private readonly viewProjection: WebGLUniformLocation | null;
  private count = 0;

  constructor(private readonly gl: WebGL2RenderingContext) {
    this.program = program(gl, vertex, fragment);
    this.viewProjection = gl.getUniformLocation(this.program, "viewProjection");
    this.vao = gl.createVertexArray();
    this.buffer = gl.createBuffer();
    gl.bindVertexArray(this.vao);
    gl.bindBuffer(gl.ARRAY_BUFFER, this.buffer);
    gl.enableVertexAttribArray(0);
    gl.vertexAttribPointer(0, 3, gl.FLOAT, false, 0, 0);
    gl.bindVertexArray(null);
  }

  /** Draws these triangles (see ringTriangles) in place of those it drew. */
  set(triangles: readonly number[]): void {
    this.gl.bindBuffer(this.gl.ARRAY_BUFFER, this.buffer);
    this.gl.bufferData(this.gl.ARRAY_BUFFER, new Float32Array(triangles), this.gl.DYNAMIC_DRAW);
    this.count = triangles.length / 3;
  }

  draw(viewProjection: mat4): void {
    if (this.count === 0) return;
    const { gl } = this;
    gl.useProgram(this.program);
    gl.uniformMatrix4fv(this.viewProjection, false, viewProjection);
    gl.disable(gl.BLEND);
    gl.bindVertexArray(this.vao);
    gl.drawArrays(gl.TRIANGLES, 0, this.count);
    gl.bindVertexArray(null);
  }

  dispose(): void {
    this.gl.deleteBuffer(this.buffer);
    this.gl.deleteVertexArray(this.vao);
    this.gl.deleteProgram(this.program);
  }
}
