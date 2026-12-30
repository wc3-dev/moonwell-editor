/**
 * Draws how far models are from the sun, for the shadows they cast (shadows.ts): by a shader that works out nothing else, and
 * one that does not even look at a texture for what has no holes, which most have not.
 */
import type { MapLayer } from "../model/model.ts";
import type { Drawn } from "./modelPass.ts";
import {
  attributes,
  is,
  modelUnits,
  type PosedFrame,
  posedGlsl,
  posedUniforms,
  type Standing,
  setPosedFrame,
  setPosedModel,
} from "./posed.ts";
import { program, shaders } from "./program.ts";
import { bindTexture, type UniformsIn, uniformsOf } from "./uniforms.ts";

/** The alpha from which on a texture that has holes covers, as the models' own shader has it. */
const covering = 0.75;

const vertex = (cut: boolean) => `#version 300 es
precision highp float;
precision highp int;
precision highp sampler2D;
${posedGlsl}
${
  cut
    ? `layout(location = ${attributes.coordinates}) in vec2 uv;
layout(location = ${attributes.moreCoordinates}) in vec2 moreUv;
out vec2 vUv;`
    : ""
}
void main() {
  vec3 n = vec3(0.0);
  vec3 t = vec3(0.0);
  gl_Position = viewProjection * posed(n, t);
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

/** What is drawn next: what has no holes, or what its texture's alpha cuts out. */
export type Casting = "whole" | "cut";

const sources = { whole: shaders(vertex(false), whole), cut: shaders(vertex(true), holed) };

const castUniforms = [...posedUniforms, "diffuse"] as const;

export class CastPass {
  private readonly programs: Record<Casting, WebGLProgram>;
  private readonly uniforms: Record<Casting, UniformsIn<typeof castUniforms>>;
  private casting: Casting = "whole";
  /** The clock of the frame, in seconds. */
  private time = 0;
  private standing: Standing | null = null;

  constructor(private readonly gl: WebGL2RenderingContext) {
    this.programs = {
      whole: program(gl, sources.whole),
      cut: program(gl, sources.cut),
    };
    this.uniforms = {
      whole: uniformsOf(gl, this.programs.whole, castUniforms),
      cut: uniformsOf(gl, this.programs.cut, castUniforms),
    };
  }

  /** Makes ready to draw one or the other in a frame. */
  begin(casting: Casting, frame: PosedFrame): void {
    const { gl } = this;
    this.casting = casting;
    this.time = frame.time;
    gl.useProgram(this.programs[casting]);
    setPosedFrame(gl, this.uniforms[casting], frame);
    gl.uniform1i(this.uniforms[casting].diffuse, modelUnits.diffuse);
  }

  /** Has the geosets after be drawn for these copies of their model. */
  use(standing: Standing): void {
    this.standing = standing;
    setPosedModel(this.gl, this.uniforms[this.casting], standing, this.time);
  }

  /** Draws a geoset by its first layer, whose picture is given. */
  draw({ vao, geoset }: Drawn, layer: MapLayer, picture: WebGLTexture): void {
    const { gl, casting, uniforms, standing } = this;
    if (!standing) return;
    const second = layer.coordinates > 0 ? is.second : 0;
    gl.bindVertexArray(vao);
    gl.uniform4i(uniforms[casting].part, geoset.look, layer.look, layer.blend, second);
    if (casting === "cut") {
      bindTexture(gl, modelUnits.diffuse, picture);
    }
    if (layer.twoSided || standing.cliff) gl.disable(gl.CULL_FACE);
    else gl.enable(gl.CULL_FACE);
    const { length } = geoset.indices;
    gl.drawElementsInstanced(gl.TRIANGLES, length, gl.UNSIGNED_SHORT, 0, standing.room.count);
  }
}
