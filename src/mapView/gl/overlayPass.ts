/**
 * What HD and Definitive Edition paint over the ground and the cliffs (overlay.ts), laid over the picture after the fog, which is
 * a pass of its own there and would hide it (fogPass.ts), and after what lies behind the water is copied, which the water paints
 * over by itself. So it is one sheet over land and water, as in Classic, whose surfaces paint it themselves.
 */
import type { mat4 } from "gl-matrix";
import { depthGlsl, depthUniforms, setDepth, setDrawn } from "./behind.ts";
import { canvasGlsl, srgbGlsl } from "./canvas.ts";
import { type FogAt, fogGlsl, fogUniforms, setFogUniforms } from "./fog.ts";
import { type Overlay, overlayGlsl, overlayUniforms, setOverlayUniforms } from "./overlay.ts";
import { fullScreen, program, shaders } from "./program.ts";
import type { Target } from "./target.ts";
import { type UniformsIn, uniformsOf } from "./uniforms.ts";

const fragment = `#version 300 es
precision highp float;
precision highp int;
uniform sampler2D behindColor;
out vec4 color;
${canvasGlsl}
${srgbGlsl}
${depthGlsl}
${fogGlsl}
${overlayGlsl}
// How far the ground goes from a pixel to the next: by the one of its two neighbours that is less far from it, as the other can
// show something else.
vec3 along(ivec2 at, vec4 here, ivec2 step) {
  ivec2 last = textureSize(behindDepth, 0) - 1;
  vec4 after = placeAt(at + step);
  vec4 before = placeAt(at - step);
  bool onward = at - step != max(at - step, ivec2(0))
    || (at + step == min(at + step, last) && abs(after.w - here.w) < abs(before.w - here.w));
  return onward ? after.xyz - here.xyz : here.xyz - before.xyz;
}
void main() {
  ivec2 at = ivec2(gl_FragCoord.xy);
  vec4 place = placeAt(at);
  vec3 light = mix(texelFetch(behindColor, at, 0).rgb, onCanvas(fogColor), fogOver(place.w, place.xyz));
  vec3 rgb = srgbOf(light);
  vec3 painted = overlaidAlong(rgb, place.xyz, along(at, place, ivec2(1, 0)), along(at, place, ivec2(0, 1)));
  if (painted == rgb) discard;
  color = vec4(onCanvas(painted), 1.0);
}`;

const sources = shaders(fullScreen, fragment);

const passUniforms = [...depthUniforms, "behindColor", ...fogUniforms, ...overlayUniforms] as const;

export class OverlayPass {
  private readonly program: WebGLProgram;
  private readonly uniforms: UniformsIn<typeof passUniforms>;
  private readonly nothing: WebGLVertexArrayObject;

  constructor(private readonly gl: WebGL2RenderingContext) {
    this.program = program(gl, sources);
    this.uniforms = uniformsOf(gl, this.program, passUniforms);
    this.nothing = gl.createVertexArray();
  }

  /** Paints where `target` has something to be painted over, by the copies of its depth and of its colours without the fog. */
  draw(viewProjection: mat4, target: Target, fog: FogAt | null, overlay: Overlay): void {
    const { gl, uniforms } = this;
    gl.useProgram(this.program);
    setDepth(gl, uniforms, target, viewProjection);
    setDrawn(gl, uniforms, target);
    setFogUniforms(gl, uniforms, fog);
    setOverlayUniforms(gl, uniforms, overlay);
    gl.bindVertexArray(this.nothing);
    gl.disable(gl.DEPTH_TEST);
    gl.disable(gl.BLEND);
    target.onlyPaintable(() => gl.drawArrays(gl.TRIANGLES, 0, 3));
    gl.enable(gl.DEPTH_TEST);
    gl.bindVertexArray(null);
  }

  dispose(): void {
    this.gl.deleteVertexArray(this.nothing);
  }
}
