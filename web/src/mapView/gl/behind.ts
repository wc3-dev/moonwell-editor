/**
 * What lies behind the water in HD and Definitive Edition, whose water bends it, fades into it by how deep it is seen
 * through and mirrors it: the picture drawn so far, copied, and its depth, which the ground, cliffs and things are drawn
 * into once more (WebGL2 does not hand out the canvas's own).
 */
import { mat4 } from "gl-matrix";
import { canvasFormat } from "./canvas.ts";
import { unbind } from "./program.ts";

/** The uniforms `depthGlsl` reads. */
export const depthUniforms = ["behindDepth", "behindBack"];

/** The uniforms `behindGlsl` reads. */
export const behindUniforms = [...depthUniforms, "behindColor", "lookRight", "lookUp", "lookAlong"];

/** The texture units the picture and its depth are bound to, in every program that reads them. */
const units = { color: 4, depth: 5 };

/**
 * `vec4 placeAt(ivec2 at)`: where what a pixel shows is, and how far along the camera's look; `bool emptyAt(ivec2 at)`:
 * whether it shows nothing.
 */
export const depthGlsl = `
uniform highp sampler2D behindDepth;
uniform mat4 behindBack;
vec4 placeAt(ivec2 at) {
  ivec2 size = textureSize(behindDepth, 0);
  at = clamp(at, ivec2(0), size - 1);
  float depth = texelFetch(behindDepth, at, 0).r;
  vec4 there = behindBack * vec4(vec3((vec2(at) + 0.5) / vec2(size), depth) * 2.0 - 1.0, 1.0);
  return vec4(there.xyz, 1.0) / there.w;
}
bool emptyAt(ivec2 at) {
  return texelFetch(behindDepth, at, 0).r == 1.0;
}`;

/** How much nearer, between two points a pixel or so apart, one surface may come for the mirrored ray to have met it. */
const steepest = 24;

/**
 * `vec3 behindAt(vec2 at)`: the picture's linear colour at a point of the canvas, 0 to 1 from its bottom left;
 * `float past(vec2 at, vec3 world)`: how much farther along the camera's look than `world` what lies there is;
 * `vec4 mirroredAt(vec3 from, vec3 way, mat4 viewProjection)`: the picture's linear colour where a ray from a point first
 * meets something in it, and how much it counts, none where it meets nothing. The ray is as long as the game's, meets
 * what it passes by no more than the game's 2 units behind, and counts less the farther it goes across the picture and
 * near its edges, as in the game (read in its shader in 3.0.1); it goes in coarse steps, halved where it meets something.
 */
export const behindGlsl = `
${depthGlsl}
uniform sampler2D behindColor;
uniform vec3 lookRight;
uniform vec3 lookUp;
uniform vec3 lookAlong;
vec3 behindAt(vec2 at) {
  vec3 rgb = texelFetch(behindColor, clamp(ivec2(at * vec2(textureSize(behindColor, 0))),
    ivec2(0), textureSize(behindColor, 0) - 1), 0).rgb;
#ifdef LIGHT
  return rgb;
#else
  return linearOf(rgb);
#endif
}
float past(vec2 at, vec3 world) {
  ivec2 size = textureSize(behindDepth, 0);
  float depth = texelFetch(behindDepth, clamp(ivec2(at * vec2(size)), ivec2(0), size - 1), 0).r;
  vec4 there = behindBack * vec4(vec3(at, depth) * 2.0 - 1.0, 1.0);
  return dot(there.xyz / there.w - world, lookAlong);
}
// How far behind what lies at a point the ray is there, along the camera's look; nearness is one over its distance.
float hiddenBy(vec2 at, float nearness) {
  ivec2 size = textureSize(behindDepth, 0);
  float depth = texelFetch(behindDepth, clamp(ivec2(at * vec2(size)), ivec2(0), size - 1), 0).r;
  return 1.0 / nearness - 1.0 / (behindBack[2][3] * (depth * 2.0 - 1.0) + behindBack[3][3]);
}
vec4 mirroredAt(vec3 from, vec3 way, mat4 viewProjection) {
  vec4 a = viewProjection * vec4(from, 1.0);
  vec4 b = viewProjection * vec4(from + way * 500.0, 1.0);
  if (a.w == b.w || a.w < 1.0) return vec4(0.0); // the map from above has no distances
  if (b.w < 1.0) b = mix(a, b, (a.w - 1.0) / (a.w - b.w));
  // On the picture, one over the distance goes evenly.
  vec3 start = vec3(a.xy / a.w * 0.5 + 0.5, 1.0 / a.w);
  vec3 go = vec3(b.xy / b.w * 0.5 + 0.5, 1.0 / b.w) - start;
  vec2 across = abs(go.xy) * vec2(textureSize(behindDepth, 0));
  float pixels = max(across.x, across.y);
  if (pixels < 1.0) return vec4(0.0);
  float steps = min(ceil(pixels), 64.0);
  bool before = true;
  for (float i = 1.0; i <= steps; i++) {
    float to = i / steps;
    vec3 p = start + go * to;
    if (any(lessThan(p.xy, vec2(0.0))) || any(greaterThan(p.xy, vec2(1.0)))) break;
    bool passed = hiddenBy(p.xy, p.z) > 0.0;
    if (passed && before) {
      float since = (i - 1.0) / steps;
      for (int k = 0; k < 5; k++) {
        float mid = (since + to) * 0.5;
        vec3 q = start + go * mid;
        if (hiddenBy(q.xy, q.z) > 0.0) to = mid;
        else since = mid;
      }
      p = start + go * to;
      vec3 q = start + go * since;
      // A steep wall comes many units nearer from one pixel to the next; past an edge the ray goes on behind it.
      float behind = hiddenBy(p.xy, p.z);
      if (behind <= 2.0 || behind - hiddenBy(q.xy, q.z) < ${steepest}.0) {
        vec2 rim = min(p.xy, 1.0 - p.xy);
        return vec4(behindAt(p.xy), min(1.0 - smoothstep(0.0, 0.6, length(p.xy - start.xy)),
          smoothstep(0.0, 0.08, min(rim.x, rim.y))));
      }
    }
    before = !passed;
  }
  return vec4(0.0);
}`;

/** The rows of a view-projection matrix that point right, up and along the camera's look, as unit vectors. */
export function looks(viewProjection: mat4): { right: number[]; up: number[]; along: number[] } {
  const row = (at: number) => [0, 4, 8].map((column) => viewProjection[column + at] ?? 0);
  const unit = (v: number[]) => {
    const length = Math.hypot(...v) || 1;
    return v.map((part) => part / length);
  };
  // Without perspective the last row is empty, and the depth's points along.
  const last = row(3);
  return {
    right: unit(row(0)),
    up: unit(row(1)),
    along: unit(Math.hypot(...last) < 1e-6 ? row(2) : last),
  };
}

export class Behind {
  private color: WebGLTexture | null = null;
  /** How far away what was drawn is, and the way it faces (each part from -1 to 1 as 0 to 1). */
  depth: WebGLTexture | null = null;
  facing: WebGLTexture | null = null;
  private readonly frame: WebGLFramebuffer;
  size: [number, number] = [0, 0];

  constructor(private readonly gl: WebGL2RenderingContext) {
    this.frame = gl.createFramebuffer();
  }

  /**
   * Draws the depth of what `draw` draws and the ways it faces (Lighting.facing), for a picture of `width` by `height`;
   * leaves the framebuffer unbound.
   */
  drawDepth(width: number, height: number, draw: () => void): void {
    const { gl } = this;
    this.fit(width, height);
    // The frame before read these: the occlusion the ways of facing at the second unit, the rest at their own.
    unbind(gl, 1, units.color, units.depth);
    gl.bindFramebuffer(gl.FRAMEBUFFER, this.frame);
    gl.viewport(0, 0, width, height);
    gl.clearColor(0.5, 0.5, 1, 1);
    gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT);
    draw();
    gl.bindFramebuffer(gl.FRAMEBUFFER, null);
  }

  /** Copies the colours of the framebuffer being read, which must have one sample a pixel or be the canvas. */
  copyColor(): void {
    const { gl } = this;
    gl.activeTexture(gl.TEXTURE0 + units.color);
    gl.bindTexture(gl.TEXTURE_2D, this.color);
    gl.copyTexSubImage2D(gl.TEXTURE_2D, 0, 0, 0, 0, 0, ...this.size);
  }

  /** Sets `depthGlsl`'s uniforms on the program in use. */
  bindDepth(uniforms: Record<string, WebGLUniformLocation | null>, viewProjection: mat4): void {
    const { gl } = this;
    gl.uniform1i(uniforms.behindDepth ?? null, units.depth);
    gl.activeTexture(gl.TEXTURE0 + units.depth);
    gl.bindTexture(gl.TEXTURE_2D, this.depth);
    const back = mat4.invert(mat4.create(), viewProjection) ?? mat4.create();
    gl.uniformMatrix4fv(uniforms.behindBack ?? null, false, back);
  }

  /** Sets `behindGlsl`'s uniforms on the program in use. */
  bind(uniforms: Record<string, WebGLUniformLocation | null>, viewProjection: mat4): void {
    const { gl } = this;
    this.bindDepth(uniforms, viewProjection);
    gl.uniform1i(uniforms.behindColor ?? null, units.color);
    gl.activeTexture(gl.TEXTURE0 + units.color);
    gl.bindTexture(gl.TEXTURE_2D, this.color);
    const { right, up, along } = looks(viewProjection);
    gl.uniform3fv(uniforms.lookRight ?? null, right);
    gl.uniform3fv(uniforms.lookUp ?? null, up);
    gl.uniform3fv(uniforms.lookAlong ?? null, along);
  }

  private fit(width: number, height: number): void {
    const { gl } = this;
    if (this.color && this.size[0] === width && this.size[1] === height) return;
    gl.deleteTexture(this.color);
    gl.deleteTexture(this.depth);
    gl.deleteTexture(this.facing);
    this.size = [width, height];
    // Made at a unit that is let go of after.
    gl.activeTexture(gl.TEXTURE0);
    const texture = (format: number) => {
      const made = gl.createTexture();
      gl.bindTexture(gl.TEXTURE_2D, made);
      gl.texStorage2D(gl.TEXTURE_2D, 1, format, width, height);
      for (const side of [gl.TEXTURE_MIN_FILTER, gl.TEXTURE_MAG_FILTER])
        gl.texParameteri(gl.TEXTURE_2D, side, gl.NEAREST);
      for (const side of [gl.TEXTURE_WRAP_S, gl.TEXTURE_WRAP_T])
        gl.texParameteri(gl.TEXTURE_2D, side, gl.CLAMP_TO_EDGE);
      return made;
    };
    this.color = texture(canvasFormat(gl));
    this.depth = texture(gl.DEPTH_COMPONENT24);
    this.facing = texture(gl.RGB10_A2);
    gl.bindFramebuffer(gl.FRAMEBUFFER, this.frame);
    gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.DEPTH_ATTACHMENT, gl.TEXTURE_2D, this.depth, 0);
    gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.TEXTURE_2D, this.facing, 0);
    gl.bindFramebuffer(gl.FRAMEBUFFER, null);
  }

  dispose(): void {
    this.gl.deleteFramebuffer(this.frame);
    this.gl.deleteTexture(this.color);
    this.gl.deleteTexture(this.depth);
    this.gl.deleteTexture(this.facing);
  }
}
