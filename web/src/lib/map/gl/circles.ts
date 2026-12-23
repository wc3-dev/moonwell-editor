/**
 * The selection: World Editor's selection circle laid on the ground round each selected thing, green. A circle's size is
 * its type's (PlacedThing.circle), or its model's for a type that names none, and picks one of the game's three pictures
 * of it, so a large circle's line is not a band. All the circles of a picture are one draw.
 */
import type { mat4 } from "gl-matrix";
import type { PlacedThing } from "../scene.ts";
import { program } from "./program.ts";

/** The pictures, each with the largest circle it is for (UI\\MiscData.txt's [SelectionCircle]). */
const pictures = [
  { most: 100, path: "ReplaceableTextures\\Selection\\SelectionCircleSmall.blp" },
  { most: 300, path: "ReplaceableTextures\\Selection\\SelectionCircleMed.blp" },
  {
    most: Number.POSITIVE_INFINITY,
    path: "ReplaceableTextures\\Selection\\SelectionCircleLarge.blp",
  },
];

/** How far above the ground a circle lies. */
const lift = 5;
/** The circle of a thing whose model has not loaded, and the least and most one sized by a model has. */
const unknown = 80;
const least = 56;
const most = 1280;

/** The picture a circle `across` game units wide is drawn with. */
export function circlePicture(across: number): string {
  return pictures.find((picture) => across <= picture.most)?.path ?? "";
}

/** How wide a thing's circle is; `radius` is how far its model reaches across the ground at scale 1, if it is known. */
export function circleAcross(
  thing: Pick<PlacedThing, "circle" | "scaleX" | "scaleY">,
  radius: number | null,
): number {
  if (thing.circle > 0) return thing.circle;
  if (radius === null) return unknown;
  // A little inside the model's farthest corner, which is mostly a weapon or a branch.
  const reach = radius * Math.max(thing.scaleX, thing.scaleY) * 0.65;
  return Math.min(Math.max(reach * 2, least), most);
}

/**
 * A circle's square round `x`, `y` as triangles, five numbers a corner (x, y, z, u, v), each at the height `on` gives for
 * it. The cells in the middle, where the picture is empty, are left out.
 */
export function circleTriangles(
  x: number,
  y: number,
  across: number,
  on: (x: number, y: number) => number,
  out: number[] = [],
): number[] {
  const cells = Math.min(Math.max(Math.ceil(across / 48), 4), 24);
  const at = (step: number) => (step / cells - 0.5) * across;
  const corner = (column: number, row: number) => {
    const [cx, cy] = [x + at(column), y + at(row)];
    out.push(cx, cy, on(cx, cy) + lift, column / cells, 1 - row / cells);
  };
  for (let row = 0; row < cells; row++) {
    for (let column = 0; column < cells; column++) {
      const far = Math.hypot(
        Math.max(Math.abs(at(column)), Math.abs(at(column + 1))),
        Math.max(Math.abs(at(row)), Math.abs(at(row + 1))),
      );
      if (far < across * 0.42) continue;
      corner(column, row);
      corner(column + 1, row);
      corner(column + 1, row + 1);
      corner(column, row);
      corner(column + 1, row + 1);
      corner(column, row + 1);
    }
  }
  return out;
}

const vertex = `#version 300 es
precision highp float;
layout(location = 0) in vec3 position;
layout(location = 1) in vec2 uv;
uniform mat4 viewProjection;
out vec2 vUv;
void main() {
  vUv = uv;
  gl_Position = viewProjection * vec4(position, 1.0);
}`;

const fragment = `#version 300 es
precision highp float;
in vec2 vUv;
uniform sampler2D picture;
out vec4 color;
void main() {
  color = vec4(0.0, 1.0, 0.0, texture(picture, vUv).a);
}`;

type Circles = { path: string; first: number; count: number };

export class CircleLayer {
  private readonly program: WebGLProgram;
  private readonly vao: WebGLVertexArrayObject;
  private readonly buffer: WebGLBuffer;
  private readonly viewProjection: WebGLUniformLocation | null;
  private readonly picture: WebGLUniformLocation | null;
  private readonly textures = new Map<string, WebGLTexture>();
  private circles: Circles[] = [];

  constructor(private readonly gl: WebGL2RenderingContext) {
    this.program = program(gl, vertex, fragment);
    this.viewProjection = gl.getUniformLocation(this.program, "viewProjection");
    this.picture = gl.getUniformLocation(this.program, "picture");
    this.vao = gl.createVertexArray();
    this.buffer = gl.createBuffer();
    gl.bindVertexArray(this.vao);
    gl.bindBuffer(gl.ARRAY_BUFFER, this.buffer);
    gl.enableVertexAttribArray(0);
    gl.vertexAttribPointer(0, 3, gl.FLOAT, false, 20, 0);
    gl.enableVertexAttribArray(1);
    gl.vertexAttribPointer(1, 2, gl.FLOAT, false, 20, 12);
    gl.bindVertexArray(null);
  }

  /** The pictures it draws with. */
  readonly wanted: readonly string[] = pictures.map((picture) => picture.path);

  setPicture(path: string, texture: WebGLTexture): void {
    this.textures.set(path, texture);
  }

  /** Draws these triangles (see circleTriangles), by their picture's path, in place of those it drew. */
  set(triangles: ReadonlyMap<string, readonly number[]>): void {
    const { gl } = this;
    let first = 0;
    this.circles = [...triangles].map(([path, numbers]) => {
      const circles = { path, first, count: numbers.length / 5 };
      first += circles.count;
      return circles;
    });
    const all = new Float32Array(first * 5);
    let at = 0;
    for (const numbers of triangles.values()) {
      all.set(numbers, at);
      at += numbers.length;
    }
    gl.bindBuffer(gl.ARRAY_BUFFER, this.buffer);
    gl.bufferData(gl.ARRAY_BUFFER, all, gl.DYNAMIC_DRAW);
  }

  draw(viewProjection: mat4): void {
    if (this.circles.length === 0) return;
    const { gl } = this;
    gl.useProgram(this.program);
    gl.uniformMatrix4fv(this.viewProjection, false, viewProjection);
    gl.uniform1i(this.picture, 0);
    gl.activeTexture(gl.TEXTURE0);
    gl.enable(gl.BLEND);
    gl.blendFunc(gl.SRC_ALPHA, gl.ONE_MINUS_SRC_ALPHA);
    gl.depthMask(false);
    gl.bindVertexArray(this.vao);
    for (const { path, first, count } of this.circles) {
      const texture = this.textures.get(path);
      if (!texture) continue;
      gl.bindTexture(gl.TEXTURE_2D, texture);
      gl.drawArrays(gl.TRIANGLES, first, count);
    }
    gl.bindVertexArray(null);
    gl.depthMask(true);
    gl.disable(gl.BLEND);
  }

  dispose(): void {
    for (const texture of this.textures.values()) this.gl.deleteTexture(texture);
    this.gl.deleteBuffer(this.buffer);
    this.gl.deleteVertexArray(this.vao);
    this.gl.deleteProgram(this.program);
  }
}
