/**
 * The game's selection circle on the ground around each thing that is chosen, green. How large it is goes by the thing's type,
 * or by its model for a type that says nothing. The game has three pictures of it, each for circles up to a size, so that a
 * large one's line is not a band.
 */
import type { mat4 } from "gl-matrix";
import { groundRules, type PlacedThing } from "../../bridge/index.ts";
import { drawnCorner, type Terrain } from "../terrain.ts";
import { canvasGlsl } from "./canvas.ts";
import { program, shaders } from "./program.ts";
import { dropTexture } from "./textures.ts";
import { tileTriangles } from "./tileStrips.ts";

const { tileSize } = groundRules;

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

/** How many numbers a corner has: its place, and where it is in the picture. */
const cornerFloats = 5;

/**
 * The corners of the triangles that some circles are drawn on: those of the tiles under each, as the ground has them (see
 * `drawnAt`), a bit higher.
 * @param water Whether they lie on the water where there is some.
 */
export function circleCorners(
  circles: readonly Circle[],
  terrain: Terrain,
  water: boolean,
): Float32Array {
  const { left, bottom, columns, rows } = terrain;
  const numbers: number[] = [];
  for (const { x, y, across } of circles) {
    const [west, south] = [x - across / 2, y - across / 2];
    const [firstColumn, firstRow] = [(west - left) / tileSize, (south - bottom) / tileSize];
    const tiles = across / tileSize;
    // No further than a tile past the map's edges, however large a type says that its circle is.
    const [lastColumn, lastRow] = [
      Math.min(firstColumn + tiles, columns),
      Math.min(firstRow + tiles, rows),
    ];
    for (let row = Math.max(Math.floor(firstRow), -1); row < lastRow; row++) {
      for (let column = Math.max(Math.floor(firstColumn), -1); column < lastColumn; column++) {
        for (const [right, above] of tileTriangles) {
          const [cornerX, cornerY] = [
            left + (column + right) * tileSize,
            bottom + (row + above) * tileSize,
          ];
          const z = drawnCorner(terrain, column + right, row + above, water) + lift;
          const [u, v] = [(cornerX - west) / across, 1 - (cornerY - south) / across];
          numbers.push(cornerX, cornerY, z, u, v);
        }
      }
    }
  }
  return Float32Array.from(numbers);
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
  float alpha = texture(picture, uv).a;
  // Its triangles go on to the edges of their tiles.
  if (any(lessThan(uv, vec2(0.0))) || any(greaterThan(uv, vec2(1.0)))) discard;
  color = vec4(onCanvas(vec3(0.0, 1.0, 0.0)), alpha * strength);
}`;

const sources = shaders(vertex, fragment);

/** The circles of one of the pictures. */
type Laid = {
  vao: WebGLVertexArrayObject;
  corners: WebGLBuffer;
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
      const corners = gl.createBuffer();
      gl.bindVertexArray(vao);
      gl.bindBuffer(gl.ARRAY_BUFFER, corners);
      gl.enableVertexAttribArray(0);
      gl.vertexAttribPointer(0, 3, gl.FLOAT, false, cornerFloats * 4, 0);
      gl.enableVertexAttribArray(1);
      gl.vertexAttribPointer(1, 2, gl.FLOAT, false, cornerFloats * 4, 12);
      gl.bindVertexArray(null);
      return { vao, corners, count: 0, picture: null };
    });
  }

  /** The files of its pictures, in the order `take` has them. */
  readonly files: readonly string[] = pictures.map(({ path }) => path);

  /** Takes one of its pictures. */
  take(index: number, picture: WebGLTexture): void {
    const laid = this.laid[index];
    if (laid) laid.picture = picture;
  }

  /** Lays circles on the ground, or with `water` on that where there is some, in place of those it laid before. */
  lay(circles: readonly Circle[], terrain: Terrain, water: boolean): void {
    const { gl } = this;
    this.laid.forEach((laid, index) => {
      const own = circles.filter(({ across }) => pictureFor(across) === index);
      if (own.length === 0 && laid.count === 0) return;
      const corners = circleCorners(own, terrain, water);
      gl.bindBuffer(gl.ARRAY_BUFFER, laid.corners);
      gl.bufferData(gl.ARRAY_BUFFER, corners, gl.DYNAMIC_DRAW);
      laid.count = corners.length / cornerFloats;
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
      gl.drawArrays(gl.TRIANGLES, 0, count);
    }
    gl.bindVertexArray(null);
    gl.depthMask(true);
    gl.disable(gl.BLEND);
  }

  dispose(): void {
    const { gl } = this;
    for (const { vao, corners, picture } of this.laid) {
      dropTexture(gl, picture);
      gl.deleteBuffer(corners);
      gl.deleteVertexArray(vao);
    }
  }
}
