/**
 * The foam along the shore in Classic: the shoreline models' particles (shore.ts), each a flat picture that drifts toward
 * land and lies the way it goes, added to what is under it, in the units' light as the water is (measured in 3.0.1).
 * Nothing is kept of a particle: a number made from its piece and its turn gives its place, way and speed, and the clock
 * its age, so the graphics card works out all of it.
 */
import type { mat4 } from "gl-matrix";
import { groundRules } from "../../bridge/index.ts";
import type { FoamEmitter, ShoreKind, ShorePiece } from "../shore.ts";
import {
  type Lighting,
  lightingUniforms,
  litGlsl,
  setLighting,
  vertexLightGlsl,
} from "./lighting.ts";
import { program } from "./program.ts";

const { tileSize } = groundRules;

/** How many particles an emitter gives off before its numbers come round again. */
const round = 4096;

const vertex = `#version 300 es
precision highp float;
precision highp int;
layout(location = 0) in vec2 corner;
layout(location = 1) in vec3 place;
layout(location = 2) in vec2 turnAndSeed;
uniform mat4 viewProjection;
uniform vec3 pivot;
uniform vec3 toward;
uniform vec3 side;
uniform vec4 motion;
uniform vec3 lifeRateMiddle;
uniform vec4 colors[3];
uniform vec3 sizes;
uniform float beat;
uniform int slots;
uniform uint emitter;
uniform bool unlit;
${vertexLightGlsl}
out vec2 uv;
out vec4 tint;
out vec3 world;
uint mixed(uint n) {
  n = (n ^ (n >> 16)) * 0x7feb352du;
  n = (n ^ (n >> 15)) * 0x846ca68bu;
  return n ^ (n >> 16);
}
uint state;
float random() {
  state = mixed(state + 0x9e3779b9u);
  return float(state >> 8) / 16777216.0;
}
vec2 quarter(vec2 v, float turns) {
  if (turns < 0.5) return v;
  if (turns < 1.5) return vec2(-v.y, v.x);
  if (turns < 2.5) return -v;
  return vec2(v.y, -v.x);
}
void main() {
  uint piece = uint(turnAndSeed.y);
  state = piece * 8u + emitter;
  float at = beat - random();
  float born = floor(at) - float(gl_InstanceID % slots);
  float age = (at - born) / lifeRateMiddle.y / lifeRateMiddle.x;
  state = mixed(piece * 8u + emitter) ^ (uint(int(born)) & ${round - 1}u);
  float speed = motion.y * (1.0 + motion.z * (random() * 2.0 - 1.0));
  float stray = motion.w * random();
  float round = 6.2831853 * random();
  vec3 up = cross(toward, side);
  vec3 way = toward * cos(stray) + (side * cos(round) + up * sin(round)) * sin(stray);
  vec3 from = pivot + side * motion.x * (random() - 0.5) + way * speed * age * lifeRateMiddle.x;
  float middle = lifeRateMiddle.z;
  bool young = age < middle;
  float part = young ? age / middle : (age - middle) / (1.0 - middle);
  tint = young ? mix(colors[0], colors[1], part) : mix(colors[1], colors[2], part);
  if (!unlit) tint.rgb = vertexLit(tint.rgb, vec3(0.0, 0.0, 1.0));
  float size = young ? mix(sizes.x, sizes.y, part) : mix(sizes.y, sizes.z, part);
  vec2 ahead = normalize(way.xy);
  vec2 right = vec2(ahead.y, -ahead.x);
  from.xy += (right * corner.x + ahead * corner.y) * size;
  world = place + vec3(quarter(from.xy, turnAndSeed.x), from.z);
  uv = vec2(corner.x, -corner.y) * 0.5 + 0.5;
  gl_Position = age < 1.0 ? viewProjection * vec4(world, 1.0) : vec4(2.0, 2.0, 2.0, 1.0);
}`;

const fragment = `#version 300 es
precision highp float;
in vec2 uv;
in vec4 tint;
in vec3 world;
uniform sampler2D picture;
out vec4 color;
${litGlsl}
void main() {
  vec4 foam = texture(picture, uv) * tint;
  color = vec4(onCanvas(foam.rgb) * (1.0 - (pbr ? inDark(world) : 0.87 * darkAt(world).y)) * foam.a * (1.0 - fogHere(world)), 0.0);
}`;

const kinds: ShoreKind[] = ["straight", "inside", "outside"];

type Pieces = { vao: WebGLVertexArrayObject; buffer: WebGLBuffer; count: number };

export class FoamLayer {
  private readonly program: WebGLProgram;
  private readonly uniforms: Record<string, WebGLUniformLocation | null>;
  private readonly corners: WebGLBuffer;
  private readonly pieces = new Map<ShoreKind, Pieces>();
  private readonly emitters = new Map<ShoreKind, readonly FoamEmitter[]>();
  private picture: WebGLTexture | null = null;
  /** The clock the foam drifts by, in seconds; the renderer sets it before each frame. */
  time = 0;

  /** @param shore The pieces of shore it runs along. */
  constructor(
    private readonly gl: WebGL2RenderingContext,
    shore: readonly ShorePiece[],
  ) {
    this.program = program(gl, vertex, fragment);
    this.uniforms = Object.fromEntries(
      [
        "viewProjection",
        "pivot",
        "toward",
        "side",
        "motion",
        "lifeRateMiddle",
        "colors",
        "sizes",
        "beat",
        "slots",
        "emitter",
        "picture",
        ...lightingUniforms,
      ].map((name) => [name, gl.getUniformLocation(this.program, name)]),
    );
    this.corners = gl.createBuffer();
    gl.bindBuffer(gl.ARRAY_BUFFER, this.corners);
    gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([-1, -1, 1, -1, -1, 1, 1, 1]), gl.STATIC_DRAW);
    for (const kind of kinds) {
      const vao = gl.createVertexArray();
      const buffer = gl.createBuffer();
      gl.bindVertexArray(vao);
      gl.bindBuffer(gl.ARRAY_BUFFER, this.corners);
      gl.enableVertexAttribArray(0);
      gl.vertexAttribPointer(0, 2, gl.FLOAT, false, 0, 0);
      gl.bindBuffer(gl.ARRAY_BUFFER, buffer);
      gl.enableVertexAttribArray(1);
      gl.vertexAttribPointer(1, 3, gl.FLOAT, false, 20, 0);
      gl.enableVertexAttribArray(2);
      gl.vertexAttribPointer(2, 2, gl.FLOAT, false, 20, 12);
      this.pieces.set(kind, { vao, buffer, count: 0 });
    }
    gl.bindVertexArray(null);
    this.lay(shore);
  }

  /** Whether the terrain has shore for the foam to run along. */
  get wanted(): boolean {
    return [...this.pieces.values()].some((pieces) => pieces.count > 0);
  }

  private lay(shore: readonly ShorePiece[]): void {
    const { gl } = this;
    for (const [kind, pieces] of this.pieces) {
      const own = shore.filter((piece) => piece.kind === kind);
      // By its tile, so that a piece keeps its particles whatever others there are.
      const seed = (piece: ShorePiece) =>
        (Math.floor(piece.x / tileSize) & 1023) * 1024 + (Math.floor(piece.y / tileSize) & 1023);
      const values = own.flatMap((piece) => [piece.x, piece.y, piece.z, piece.turns, seed(piece)]);
      gl.bindBuffer(gl.ARRAY_BUFFER, pieces.buffer);
      gl.bufferData(gl.ARRAY_BUFFER, new Float32Array(values), gl.STATIC_DRAW);
      pieces.count = own.length;
    }
  }

  /** The emitters of a kind's model, once it has loaded. */
  setEmitters(kind: ShoreKind, emitters: readonly FoamEmitter[]): void {
    this.emitters.set(kind, emitters);
  }

  /** The foam's picture, once it has loaded. */
  setPicture(picture: WebGLTexture): void {
    this.gl.deleteTexture(this.picture);
    this.picture = picture;
  }

  /** Draws the foam over the water, in its light. */
  draw(viewProjection: mat4, light: Lighting): void {
    const { gl, uniforms } = this;
    if (!this.picture || !this.wanted) return;
    gl.useProgram(this.program);
    gl.uniformMatrix4fv(uniforms.viewProjection ?? null, false, viewProjection);
    setLighting(gl, uniforms, light);
    gl.activeTexture(gl.TEXTURE0);
    gl.bindTexture(gl.TEXTURE_2D, this.picture);
    gl.uniform1i(uniforms.picture ?? null, 0);
    gl.enable(gl.BLEND);
    gl.blendFunc(gl.ONE, gl.ONE);
    gl.depthMask(false);
    for (const [kind, pieces] of this.pieces) {
      if (pieces.count === 0) continue;
      gl.bindVertexArray(pieces.vao);
      for (const [index, emitter] of (this.emitters.get(kind) ?? []).entries()) {
        const slots = Math.ceil(emitter.life * emitter.rate);
        if (slots < 1) continue;
        gl.vertexAttribDivisor(1, slots);
        gl.vertexAttribDivisor(2, slots);
        gl.uniform3fv(uniforms.pivot ?? null, emitter.pivot);
        gl.uniform3fv(uniforms.toward ?? null, emitter.toward);
        gl.uniform3fv(uniforms.side ?? null, emitter.side);
        gl.uniform4f(
          uniforms.motion ?? null,
          emitter.length,
          emitter.speed,
          emitter.variation,
          emitter.latitude,
        );
        gl.uniform3f(uniforms.lifeRateMiddle ?? null, emitter.life, emitter.rate, emitter.middle);
        gl.uniform4fv(uniforms.colors ?? null, emitter.colors);
        gl.uniform3fv(uniforms.sizes ?? null, emitter.sizes);
        gl.uniform1f(uniforms.beat ?? null, (this.time * emitter.rate) % round);
        gl.uniform1i(uniforms.slots ?? null, slots);
        gl.uniform1ui(uniforms.emitter ?? null, index);
        gl.drawArraysInstanced(gl.TRIANGLE_STRIP, 0, 4, pieces.count * slots);
      }
    }
    gl.depthMask(true);
    gl.blendFunc(gl.SRC_ALPHA, gl.ONE_MINUS_SRC_ALPHA);
    gl.bindVertexArray(null);
  }

  dispose(): void {
    const { gl } = this;
    for (const pieces of this.pieces.values()) {
      gl.deleteBuffer(pieces.buffer);
      gl.deleteVertexArray(pieces.vao);
    }
    gl.deleteBuffer(this.corners);
    gl.deleteTexture(this.picture);
    gl.deleteProgram(this.program);
  }
}
