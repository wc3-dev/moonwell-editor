/**
 * Draws how far models are and nothing else of them: from the sun, for the shadows they cast (shadows.ts), or from the camera, ahead of
 * the models themselves (ahead.ts). One shader works out nothing else, and another does not even look at a texture, for what has
 * no holes, which most have not. The order does not matter, so all that differ in
 * nothing but what a shader can read of them are drawn in one call: what each draw goes by is in a record of a buffer.
 */
import { blends } from "../model/layers.ts";
import { copyUnits } from "./copies.ts";
import { framesOf } from "./frames.ts";
import { type Drawn, textureAt } from "./modelPass.ts";
import { nearerBy, nearerGlsl } from "./modelShader.ts";
import { Draws, multiDrawGlsl, multiDrawUniforms, takeMultiDraw } from "./multiDraw.ts";
import {
  attributes,
  blockRecords,
  goneOn,
  is,
  modelUnits,
  type PosedFrame,
  posedGlsl,
  posedUniforms,
  recordedGlsl,
  recordInts,
  type Standing,
  setPosedFrame,
} from "./posed.ts";
import { program, shaders } from "./program.ts";
import { bindTexture, type UniformsIn, uniformsOf } from "./uniforms.ts";
import type { VertexPage } from "./vertices.ts";

/** The alpha from which on a texture that has holes covers, as the models' own shader has it. */
const covering = 0.75;

const vertex = (cut: boolean, seen: boolean) => `#version 300 es${multiDrawGlsl}
precision highp float;
precision highp int;
precision highp sampler2D;
${
  cut
    ? `layout(location = ${attributes.coordinates}) in vec2 uv;
layout(location = ${attributes.moreCoordinates}) in vec2 moreUv;
out vec2 vUv;`
    : ""
}
${posedGlsl(recordedGlsl)}
${seen ? nearerGlsl : ""}
void main() {
  takeRecord();
  vec3 n = vec3(0.0);
  vec3 t = vec3(0.0);
  gl_Position = viewProjection * posed(n, t);
  ${seen ? `if (model.w == 0) gl_Position.z = nearerDepth(gl_Position.z, gl_Position.w, ${nearerBy.solid});` : ""}
  // What shows nothing at this moment casts nothing.
  if (framed(looks, part.x).a * framed(looks, part.y).x * pace.y < 0.01) gl_Position = vec4(2.0, 2.0, 2.0, 1.0);
  ${cut ? `vUv = moved(is(${is.second}) ? moreUv : uv);` : ""}
}`;

const whole = `#version 300 es
void main() {
}`;

const holed = `#version 300 es
precision highp float;
in vec2 vUv;
uniform sampler2D diffuse;
void main() {
  if (texture(diffuse, vUv).a < ${covering}) discard;
}`;

/** What is drawn: all of it, or what its texture's alpha leaves. */
type Casting = "whole" | "cut";

// Seen by the camera, each lies just where modelShader.ts has it.
const sourcesOf = (seen: boolean) => ({
  whole: shaders(vertex(false, seen), whole),
  cut: shaders(vertex(true, seen), holed),
});
const sources = { sun: sourcesOf(false), eye: sourcesOf(true) };

const castUniforms = [...posedUniforms, ...multiDrawUniforms, "diffuse"] as const;

/** Geosets that are drawn in one call, by what they have in common. */
type Group = {
  casting: Casting;
  /** Whether both of their sides cast. */
  sided: boolean;
  page: VertexPage;
  /** The list with the copies seen (copies.ts). */
  list: WebGLTexture;
  /** What cuts them out; null for what has no holes. */
  picture: WebGLTexture | null;
  draws: { standing: Standing; drawn: Drawn }[];
};

/** How many bytes a block of records is long, and what the place it begins at is a multiple of, at most, on any card. */
const blockBytes = blockRecords * recordInts * 4;
const step = 256 / (recordInts * 4);

export class CastPass {
  private readonly programs: Record<Casting, WebGLProgram>;
  private readonly uniforms: Record<Casting, UniformsIn<typeof castUniforms>>;
  private readonly multiDraw: ReturnType<typeof takeMultiDraw>;
  private readonly buffer: WebGLBuffer;
  private ints = new Int32Array(0);
  private readonly draws = new Draws(blockRecords);
  /** What is to be drawn of a frame, by what cuts it out. */
  private readonly groups = new Map<WebGLTexture | null, Group[]>();
  private frame: PosedFrame | null = null;

  constructor(
    private readonly gl: WebGL2RenderingContext,
    /** Who sees them. */
    by: keyof typeof sources,
  ) {
    this.programs = {
      whole: program(gl, sources[by].whole),
      cut: program(gl, sources[by].cut),
    };
    this.uniforms = {
      whole: uniformsOf(gl, this.programs.whole, castUniforms),
      cut: uniformsOf(gl, this.programs.cut, castUniforms),
    };
    this.multiDraw = takeMultiDraw(gl);
    this.buffer = gl.createBuffer();
  }

  /** Makes ready to draw in a frame. */
  begin(frame: PosedFrame): void {
    this.frame = frame;
    this.groups.clear();
  }

  /** Has a solid geoset be drawn by its first layer, for these copies of its model; nothing of one that leaves no depth. */
  add(standing: Standing, drawn: Drawn): void {
    const [first] = drawn.layers;
    if (!first || first.layer.noDepth) return;
    const cut = first.layer.blend === blends.key;
    const picture = cut ? textureAt(first, standing.stored, this.frame?.time ?? 0) : null;
    const { page } = drawn.place;
    const list = standing.room.page.texture;
    const sided = first.layer.twoSided || standing.cliff;
    const groups = this.groups.get(picture) ?? [];
    this.groups.set(picture, groups);
    const isOf = (each: Group) => each.sided === sided && each.page === page && each.list === list;
    let group = groups.find(isOf);
    if (!group) {
      group = { casting: cut ? "cut" : "whole", sided, page, list, picture, draws: [] };
      groups.push(group);
    }
    group.draws.push({ standing, drawn });
  }

  /** Draws all that was added. */
  draw(): void {
    const { gl, frame, buffer } = this;
    const groups = [...this.groups.values()].flat();
    if (!frame || groups.length === 0) return;
    gl.bindBuffer(gl.UNIFORM_BUFFER, buffer);
    gl.bufferData(gl.UNIFORM_BUFFER, this.recordsOf(groups, frame.time), gl.STREAM_DRAW);
    let at = 0;
    for (const casting of ["whole", "cut"] as const) {
      gl.useProgram(this.programs[casting]);
      setPosedFrame(gl, this.uniforms[casting], frame);
      gl.uniform1i(this.uniforms[casting].diffuse, modelUnits.diffuse);
      for (const group of groups) {
        if (group.casting === casting) this.drawGroup(group, at);
        at += roomOf(group);
      }
      at = 0;
    }
  }

  // Draws a group, whose records begin with the one at `from`.
  private drawGroup({ casting, sided, page, list, picture, draws }: Group, from: number): void {
    const { gl } = this;
    gl.bindVertexArray(page.vao);
    bindTexture(gl, copyUnits.list, list);
    if (picture) bindTexture(gl, modelUnits.diffuse, picture);
    if (sided) gl.disable(gl.CULL_FACE);
    else gl.enable(gl.CULL_FACE);
    draws.forEach(({ standing, drawn }, index) => {
      this.draws.add(drawn.geoset.indices.length, drawn.place.start, standing.room.count);
      if (!this.draws.isFull && index < draws.length - 1) return;
      const first = from + index - (index % blockRecords);
      const start = first * recordInts * 4;
      gl.bindBufferRange(gl.UNIFORM_BUFFER, 0, this.buffer, start, blockBytes);
      this.draws.draw(gl, this.multiDraw, this.uniforms[casting]);
    });
  }

  // The records of groups one after another, and a block's length more, as all of a block has to be there.
  private recordsOf(groups: readonly Group[], time: number): Int32Array<ArrayBuffer> {
    const many = groups.reduce((all, group) => all + roomOf(group), blockRecords);
    if (this.ints.length < many * recordInts) this.ints = new Int32Array(many * recordInts);
    const { ints } = this;
    const floats = new Float32Array(ints.buffer);
    let from = 0;
    for (const group of groups) {
      group.draws.forEach((draw, index) => {
        putRecord(draw, time, ints, floats, (from + index) * recordInts);
      });
      from += roomOf(group);
    }
    return ints.subarray(0, many * recordInts);
  }

  dispose(): void {
    this.gl.deleteBuffer(this.buffer);
  }
}

/** How many records a group takes: as many as it has draws, and up to where the next may begin. */
const roomOf = ({ draws }: Group) => Math.ceil(draws.length / step) * step;

/** Writes what a draw goes by as `takeRecord` reads it (posed.ts). */
function putRecord(
  { standing, drawn }: Group["draws"][0],
  time: number,
  ints: Int32Array,
  floats: Float32Array,
  at: number,
): void {
  const { stored, first, room, cliff, strength } = standing;
  const { boneTexels, frames, rate, stride } = stored.model.animation;
  const layer = drawn.layers[0]?.layer;
  const { poses, looks } = stored;
  ints[at] = room.first;
  ints[at + 1] = first;
  ints[at + 2] = frames;
  ints[at + 3] = (poses ? boneTexels : 0) | (stride << 3) | (cliff ? 1 << 5 : 0);
  if (poses) ints.set(framesOf(poses), at + 4);
  ints[at + 7] = drawn.geoset.look;
  ints.set(framesOf(looks), at + 8);
  ints[at + 11] = layer?.look ?? 0;
  floats[at + 12] = rate;
  floats[at + 13] = strength;
  floats[at + 14] = goneOn(stored, time);
  ints[at + 15] = layer?.coordinates ? is.second : 0;
}
