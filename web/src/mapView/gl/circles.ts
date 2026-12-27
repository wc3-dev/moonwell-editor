/**
 * The game's selection circle on the ground around each thing that is chosen, green. How large it is goes by the thing's type,
 * or by its model for a type that says nothing. The game has three pictures of it, each for circles up to a size, so that a
 * large one's line is not a band.
 */
import type { mat4 } from "gl-matrix";
import type { PlacedThing } from "../../bridge/index.ts";
import { canvasGlsl } from "./canvas.ts";
import { program, shaders } from "./program.ts";
import { dropTexture } from "./textures.ts";

/** The pictures, each with how far across the largest circle is that has it (UI\MiscData.txt, [SelectionCircle]). */
const pictures = [
  { most: 100, path: "ReplaceableTextures\\Selection\\SelectionCircleSmall.blp" },
  { most: 300, path: "ReplaceableTextures\\Selection\\SelectionCircleMed.blp" },
  {
    most: Number.POSITIVE_INFINITY,
    path: "ReplaceableTextures\\Selection\\SelectionCircleLarge.blp",
  },
] as const;

/** How far above the ground it lies. */
const lift = 5;
/**
 * How far across it is around a thing whose model has not loaded, and at least and at most where the model says so. Up to
 * `whole` it goes round all of the model, whose own body would hide it else.
 */
const sizes = { unknown: 80, least: 56, whole: 112, most: 1280 };
/** How much of its middle, from there out, is empty in all three pictures. */
const empty = 0.42;

/** A circle on the ground, by its middle. */
export type Circle = { x: number; y: number; across: number };

/** Which of the pictures a circle has. */
export const pictureFor = (across: number): number =>
  pictures.findIndex(({ most }) => across <= most);

/**
 * How far across a thing's circle is.
 * @param reach How far its model reaches over the ground at a scale of 1; null while that is not known.
 */
export function acrossOf(
  { circle, scaleX, scaleY }: Pick<PlacedThing, "circle" | "scaleX" | "scaleY">,
  reach: number | null,
): number {
  if (circle > 0) return circle;
  if (reach === null) return sizes.unknown;
  // A little inside the model's furthest corner, which is mostly a weapon or a branch.
  const all = reach * Math.max(scaleX, scaleY) * 2;
  const across = Math.max(all * 0.65, Math.min(all, sizes.whole));
  return Math.min(Math.max(across, sizes.least), sizes.most);
}

/** The net of cells a circle is laid with. */
type Net = {
  /** Where its corners are in the picture, from 0 to 1. */
  corners: readonly (readonly [u: number, v: number])[];
  /** The numbers of the corners of its triangles. */
  triangles: readonly number[];
};

/** The nets by how many cells they have each way. */
const nets = new Map<number, Net>();

/** The net of so many cells each way, but for those in the empty middle. */
function netOf(cells: number): Net {
  const made = nets.get(cells);
  if (made) return made;
  const corners: [number, number][] = [];
  const triangles: number[] = [];
  const numbers = new Map<number, number>();
  const cornerAt = (column: number, row: number): number => {
    const place = row * (cells + 1) + column;
    const number = numbers.get(place) ?? corners.length;
    if (number === corners.length) corners.push([column / cells, row / cells]);
    numbers.set(place, number);
    return number;
  };
  const far = (cell: number) =>
    Math.max(Math.abs(cell - cells / 2), Math.abs(cell + 1 - cells / 2));
  for (let row = 0; row < cells; row++) {
    for (let column = 0; column < cells; column++) {
      if (Math.hypot(far(column), far(row)) < empty * cells) continue;
      const [from, across] = [cornerAt(column, row), cornerAt(column + 1, row + 1)];
      triangles.push(
        from,
        cornerAt(column + 1, row),
        across,
        from,
        across,
        cornerAt(column, row + 1),
      );
    }
  }
  const net = { corners, triangles };
  nets.set(cells, net);
  return net;
}

/** How many numbers a corner has: its place, and where it is in the picture. */
const cornerFloats = 5;

/** The corners of some circles, each as high as `heightAt` says it is there, and the numbers of their triangles' corners. */
export function netsOf(
  circles: readonly Circle[],
  heightAt: (x: number, y: number) => number,
): { corners: Float32Array; triangles: Uint32Array } {
  // Cells small enough to follow the ground.
  const laid = circles.map((circle) => ({
    ...circle,
    net: netOf(Math.min(Math.max(Math.ceil(circle.across / 48), 4), 24)),
  }));
  const count = (part: keyof Net) => laid.reduce((sum, { net }) => sum + net[part].length, 0);
  const corners = new Float32Array(count("corners") * cornerFloats);
  const triangles = new Uint32Array(count("triangles"));
  let [at, next] = [0, 0];
  for (const { x, y, across, net } of laid) {
    const first = at / cornerFloats;
    for (const [u, v] of net.corners) {
      const [cornerX, cornerY] = [x + (u - 0.5) * across, y + (v - 0.5) * across];
      corners[at++] = cornerX;
      corners[at++] = cornerY;
      corners[at++] = heightAt(cornerX, cornerY) + lift;
      corners[at++] = u;
      corners[at++] = 1 - v;
    }
    for (const corner of net.triangles) triangles[next++] = first + corner;
  }
  return { corners, triangles };
}

const vertex = `#version 300 es
precision highp float;
layout(location = 0) in vec3 position;
layout(location = 1) in vec2 corner;
uniform mat4 viewProjection;
out vec2 uv;
void main() {
  uv = corner;
  gl_Position = viewProjection * vec4(position, 1.0);
}`;

const fragment = `#version 300 es
precision highp float;
in vec2 uv;
uniform sampler2D picture;
uniform float strength;
out vec4 color;
${canvasGlsl}
void main() {
  color = vec4(onCanvas(vec3(0.0, 1.0, 0.0)), texture(picture, uv).a * strength);
}`;

const sources = shaders(vertex, fragment);

/** The circles of one of the pictures. */
type Laid = {
  vao: WebGLVertexArrayObject;
  corners: WebGLBuffer;
  triangles: WebGLBuffer;
  /** How many corners its triangles have. */
  count: number;
  picture: WebGLTexture | null;
};

export class CircleLayer {
  private readonly program: WebGLProgram;
  private readonly viewProjection: WebGLUniformLocation | null;
  private readonly picture: WebGLUniformLocation | null;
  private readonly strength: WebGLUniformLocation | null;
  private readonly laid: readonly Laid[];

  constructor(private readonly gl: WebGL2RenderingContext) {
    this.program = program(gl, sources);
    this.viewProjection = gl.getUniformLocation(this.program, "viewProjection");
    this.picture = gl.getUniformLocation(this.program, "picture");
    this.strength = gl.getUniformLocation(this.program, "strength");
    this.laid = pictures.map((): Laid => {
      const vao = gl.createVertexArray();
      const [corners, triangles] = [gl.createBuffer(), gl.createBuffer()];
      gl.bindVertexArray(vao);
      gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, triangles);
      gl.bindBuffer(gl.ARRAY_BUFFER, corners);
      gl.enableVertexAttribArray(0);
      gl.vertexAttribPointer(0, 3, gl.FLOAT, false, cornerFloats * 4, 0);
      gl.enableVertexAttribArray(1);
      gl.vertexAttribPointer(1, 2, gl.FLOAT, false, cornerFloats * 4, 12);
      gl.bindVertexArray(null);
      return { vao, corners, triangles, count: 0, picture: null };
    });
  }

  /** The files of its pictures, in the order `take` has them. */
  readonly files: readonly string[] = pictures.map(({ path }) => path);

  /** Takes one of its pictures. */
  take(index: number, picture: WebGLTexture): void {
    const laid = this.laid[index];
    if (laid) laid.picture = picture;
  }

  /** Lays circles in place of those it laid before, each corner as high as `heightAt` says it is there. */
  lay(circles: readonly Circle[], heightAt: (x: number, y: number) => number): void {
    const { gl } = this;
    this.laid.forEach((laid, index) => {
      const own = circles.filter(({ across }) => pictureFor(across) === index);
      if (own.length === 0 && laid.count === 0) return;
      const { corners, triangles } = netsOf(own, heightAt);
      gl.bindBuffer(gl.ARRAY_BUFFER, laid.corners);
      gl.bufferData(gl.ARRAY_BUFFER, corners, gl.DYNAMIC_DRAW);
      gl.bindVertexArray(laid.vao);
      gl.bufferData(gl.ELEMENT_ARRAY_BUFFER, triangles, gl.DYNAMIC_DRAW);
      gl.bindVertexArray(null);
      laid.count = triangles.length;
    });
  }

  /** @param strength How much of them shows, from 0 to 1. */
  draw(viewProjection: mat4, strength: number): void {
    const { gl } = this;
    const laid = this.laid.filter(({ count, picture }) => count > 0 && picture);
    if (laid.length === 0) return;
    gl.useProgram(this.program);
    gl.uniformMatrix4fv(this.viewProjection, false, viewProjection);
    gl.uniform1i(this.picture, 0);
    gl.uniform1f(this.strength, strength);
    gl.activeTexture(gl.TEXTURE0);
    gl.enable(gl.BLEND);
    gl.blendFunc(gl.SRC_ALPHA, gl.ONE_MINUS_SRC_ALPHA);
    gl.depthMask(false);
    for (const { vao, count, picture } of laid) {
      gl.bindTexture(gl.TEXTURE_2D, picture);
      gl.bindVertexArray(vao);
      gl.drawElements(gl.TRIANGLES, count, gl.UNSIGNED_INT, 0);
    }
    gl.bindVertexArray(null);
    gl.depthMask(true);
    gl.disable(gl.BLEND);
  }

  dispose(): void {
    const { gl } = this;
    for (const { vao, corners, triangles, picture } of this.laid) {
      dropTexture(gl, picture);
      gl.deleteBuffer(corners);
      gl.deleteBuffer(triangles);
      gl.deleteVertexArray(vao);
    }
  }
}
