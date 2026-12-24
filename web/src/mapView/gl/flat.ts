/** Draws lines and triangles in plain colours, whatever the light: what the editor adds to the map to work on it. */
import type { mat4 } from "gl-matrix";
import { canvasGlsl } from "./canvas.ts";
import { program } from "./program.ts";

/** Red, green and blue, from 0 to 1. */
export type Rgb = readonly [red: number, green: number, blue: number];

/** How many numbers a corner has: its place and its colour. */
const cornerFloats = 6;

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

/** The corners of lines, two each, or of triangles, three each, as they are put together. */
export class Corners {
  readonly numbers: number[] = [];

  add(x: number, y: number, z: number, [red, green, blue]: Rgb): void {
    this.numbers.push(x, y, z, red, green, blue);
  }
}

/** Some lines or triangles on the card. */
type Shape = { vao: WebGLVertexArrayObject; buffer: WebGLBuffer; count: number };

export class FlatPass<Name extends string> {
  private readonly program: WebGLProgram;
  private readonly viewProjection: WebGLUniformLocation | null;
  private readonly shapes = new Map<Name, Shape>();

  constructor(private readonly gl: WebGL2RenderingContext) {
    this.program = program(gl, vertex, fragment);
    this.viewProjection = gl.getUniformLocation(this.program, "viewProjection");
  }

  /** Has the shape of this name be these corners. */
  set(name: Name, { numbers }: Corners): void {
    const { gl } = this;
    const shape = this.shapes.get(name) ?? this.make();
    this.shapes.set(name, shape);
    gl.bindBuffer(gl.ARRAY_BUFFER, shape.buffer);
    gl.bufferData(gl.ARRAY_BUFFER, new Float32Array(numbers), gl.DYNAMIC_DRAW);
    shape.count = numbers.length / cornerFloats;
  }

  /** Draws the shapes of these names, all lines or all triangles. */
  draw(viewProjection: mat4, names: readonly Name[], what: "lines" | "triangles" = "lines"): void {
    const { gl } = this;
    const shapes = names.map((name) => this.shapes.get(name)).filter((shape) => shape?.count);
    if (shapes.length === 0) return;
    gl.useProgram(this.program);
    gl.uniformMatrix4fv(this.viewProjection, false, viewProjection);
    gl.disable(gl.BLEND);
    for (const shape of shapes) {
      gl.bindVertexArray(shape?.vao ?? null);
      gl.drawArrays(what === "lines" ? gl.LINES : gl.TRIANGLES, 0, shape?.count ?? 0);
    }
    gl.bindVertexArray(null);
  }

  private make(): Shape {
    const { gl } = this;
    const vao = gl.createVertexArray();
    const buffer = gl.createBuffer();
    gl.bindVertexArray(vao);
    gl.bindBuffer(gl.ARRAY_BUFFER, buffer);
    for (const place of [0, 1]) {
      gl.enableVertexAttribArray(place);
      gl.vertexAttribPointer(place, 3, gl.FLOAT, false, cornerFloats * 4, place * 12);
    }
    gl.bindVertexArray(null);
    return { vao, buffer, count: 0 };
  }

  dispose(): void {
    const { gl } = this;
    for (const { vao, buffer } of this.shapes.values()) {
      gl.deleteBuffer(buffer);
      gl.deleteVertexArray(vao);
    }
    gl.deleteProgram(this.program);
  }
}
