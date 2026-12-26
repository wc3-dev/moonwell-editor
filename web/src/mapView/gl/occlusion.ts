/**
 * The soft dark where surfaces meet, at the foot of a cliff and in the ground's folds, which HD and Definitive Edition
 * lay over everything but the water (the game's ambient occlusion). Around each pixel it looks how much of what lies near
 * stands before the way the surface faces. The game goes by the way its light has a surface face, its slopes steeper than
 * they are and with their normal maps, so steep ground darkens itself (seen in 3.0.1).
 */
import type { mat4 } from "gl-matrix";
import { depthGlsl, depthUniforms, setDepth } from "./behind.ts";
import { fullScreen, program, shaders } from "./program.ts";
import type { Target } from "./target.ts";

/**
 * How far around it looks, in the map's units, how much of the way to it something must rise over the surface to count,
 * and how strong and steep the dark is. Reach, strength and power are the game's own (PostProcessingConfig.txt, and
 * 4.3 from Intel's ASSAO, which it uses); the rise is measured in 3.0.1 on three tilesets, where the file says 0.5.
 */
const reach = 40;
const rise = 0.55;
const strength = 1.2 * 4.3;
const power = 5;

/** How many places it looks at for each pixel, and how far out the farthest is, as a share of the reach. */
const looks = 16;
const farthest = 0.9;

/** How much less a place counts that stands far before the surface. */
const halo = 0.6;

/** How many pixels apart the ones are that each round of the blur evens out, across and then up. */
const rounds = [1, 2];

/** A number as GLSL writes a float. */
const float = (value: number) => value.toFixed(4);

const measuring = `#version 300 es
precision highp float;
uniform sampler2D facing;
uniform float across; // how many pixels a unit takes, a unit away
out vec4 color;
${depthGlsl}
void main() {
  ivec2 at = ivec2(gl_FragCoord.xy);
  color = vec4(1.0);
  if (emptyAt(at)) return;
  vec4 here = placeAt(at);
  vec3 n = normalize(texelFetch(facing, at, 0).xyz * 2.0 - 1.0);
  float wide = ${float(reach * farthest)} * across / here.w;
  // Every pixel of four by four turns the places another way, which the blur evens out.
  int turn = ((at.x ^ at.y) & 1) << 3 | (at.y & 1) << 2 | ((at.x ^ at.y) & 2) | (at.y & 2) >> 1;
  float sum = 0.0;
  float weights = 0.0;
  for (int i = 0; i < ${looks}; i++) {
    float angle = (float(turn) / 16.0 + float(i) * 0.61803399) * 6.2831853;
    ivec2 to = ivec2(round(vec2(cos(angle), sin(angle)) * (float(i) + 0.5) / ${looks}.0 * wide));
    if (to == ivec2(0)) continue; // no way at all but the rounding of the depth
    vec4 there = placeAt(at + to);
    vec3 way = there.xyz - here.xyz;
    float square = dot(way, way);
    // What stands far before the surface only hides it from the camera: it counts less (ASSAO's way against halos).
    float weight = 1.0 - ${float(halo)} * (1.0 - clamp(2.0 - (here.w - there.w) / ${float(reach)}, 0.0, 1.0));
    weights += weight;
    sum += weight * max(dot(n, way) / sqrt(square) - ${float(rise)}, 0.0) * max(1.0 - square / ${float(reach * reach)}, 0.0);
  }
  float left = clamp(1.0 - ${float(strength)} * sum / max(weights, 1.0), 0.0, 1.0);
  color = vec4(vec3(pow(left, ${float(power)})), 1.0);
}`;

/** The measured dark, evened out over the four pixels around that lie on the same surface. */
const blurring = `#version 300 es
precision highp float;
uniform sampler2D measured;
uniform ivec2 along;
out vec4 color;
${depthGlsl}
void main() {
  ivec2 at = ivec2(gl_FragCoord.xy);
  float here = placeAt(at).w;
  float sum = 0.0;
  float weights = 0.0;
  for (int i = -2; i <= 2; i++) {
    ivec2 to = clamp(at + along * i, ivec2(0), textureSize(measured, 0) - 1);
    // Four pixels' turns count alike: the two outermost are the same turn.
    float weight = (abs(i) == 2 ? 0.5 : 1.0) * max(1.0 - abs(placeAt(to).w - here) / ${float(reach / 2)}, 0.0);
    sum += texelFetch(measured, to, 0).r * weight;
    weights += weight;
  }
  color = vec4(vec3(sum / weights), 1.0);
}`;

const sources = {
  measure: shaders(fullScreen, measuring),
  blur: shaders(fullScreen, blurring),
};

export class Occlusion {
  private readonly measure: WebGLProgram;
  private readonly blur: WebGLProgram;
  private readonly measureUniforms: Record<string, WebGLUniformLocation | null>;
  private readonly blurUniforms: Record<string, WebGLUniformLocation | null>;
  private readonly frame: WebGLFramebuffer;
  private readonly nothing: WebGLVertexArrayObject;
  private textures: WebGLTexture[] = [];
  private size: [number, number] = [0, 0];

  constructor(private readonly gl: WebGL2RenderingContext) {
    this.measure = program(gl, sources.measure);
    this.blur = program(gl, sources.blur);
    const uniforms = (made: WebGLProgram, names: string[]) =>
      Object.fromEntries(names.map((name) => [name, gl.getUniformLocation(made, name)]));
    this.measureUniforms = uniforms(this.measure, [...depthUniforms, "facing", "across"]);
    this.blurUniforms = uniforms(this.blur, [...depthUniforms, "measured", "along"]);
    this.frame = gl.createFramebuffer();
    this.nothing = gl.createVertexArray();
  }

  /** Darkens what is drawn into `target`, by the copies of its depth and the ways it faces. */
  draw(viewProjection: mat4, target: Target): void {
    const { gl } = this;
    this.fit(...target.size);
    const [one = null, two = null] = this.textures;
    gl.disable(gl.DEPTH_TEST);
    gl.disable(gl.BLEND);
    gl.bindVertexArray(this.nothing);
    gl.bindFramebuffer(gl.FRAMEBUFFER, this.frame);

    gl.useProgram(this.measure);
    setDepth(gl, this.measureUniforms, target, viewProjection);
    gl.activeTexture(gl.TEXTURE1);
    gl.bindTexture(gl.TEXTURE_2D, target.facing);
    gl.uniform1i(this.measureUniforms.facing ?? null, 1);
    gl.uniform1f(this.measureUniforms.across ?? null, pixelsAcross(viewProjection, this.size[0]));
    this.onto(one);
    gl.drawArrays(gl.TRIANGLES, 0, 3);

    gl.useProgram(this.blur);
    setDepth(gl, this.blurUniforms, target, viewProjection);
    gl.activeTexture(gl.TEXTURE1);
    gl.uniform1i(this.blurUniforms.measured ?? null, 1);
    const ways = rounds.flatMap((step): [number, number][] => [
      [step, 0],
      [0, step],
    ]);
    let [from, to] = [one, two];
    for (const [index, way] of ways.entries()) {
      gl.bindTexture(gl.TEXTURE_2D, from);
      gl.uniform2i(this.blurUniforms.along ?? null, ...way);
      if (index === ways.length - 1) {
        target.goOn();
        gl.enable(gl.BLEND);
        gl.blendFunc(gl.ZERO, gl.SRC_COLOR);
      } else {
        this.onto(to);
        [from, to] = [to, from];
      }
      gl.drawArrays(gl.TRIANGLES, 0, 3);
    }
    gl.bindVertexArray(null);
    gl.enable(gl.DEPTH_TEST);
  }

  private onto(texture: WebGLTexture | null): void {
    const { gl } = this;
    gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.TEXTURE_2D, texture, 0);
  }

  private fit(width: number, height: number): void {
    const { gl } = this;
    if (this.textures.length > 0 && this.size[0] === width && this.size[1] === height) return;
    for (const texture of this.textures) gl.deleteTexture(texture);
    this.size = [width, height];
    this.textures = [0, 1].map(() => {
      const made = gl.createTexture();
      gl.bindTexture(gl.TEXTURE_2D, made);
      gl.texStorage2D(gl.TEXTURE_2D, 1, gl.R8, width, height);
      for (const side of [gl.TEXTURE_MIN_FILTER, gl.TEXTURE_MAG_FILTER])
        gl.texParameteri(gl.TEXTURE_2D, side, gl.NEAREST);
      return made;
    });
  }

  dispose(): void {
    const { gl } = this;
    for (const texture of this.textures) gl.deleteTexture(texture);
    gl.deleteFramebuffer(this.frame);
    gl.deleteVertexArray(this.nothing);
  }
}

/** How many of a picture's `width` pixels something a unit wide takes, a unit from the camera. */
export function pixelsAcross(viewProjection: mat4, width: number): number {
  const [a = 0, b = 0, c = 0] = [viewProjection[0], viewProjection[4], viewProjection[8]];
  return (Math.hypot(a, b, c) * width) / 2;
}
