/**
 * HD's and Definitive Edition's fog over what is solid, laid over the picture by how far away what it shows is, as the
 * game does: after the dark where surfaces meet (occlusion.ts), and not where there is no surface at all.
 */
import type { mat4 } from "gl-matrix";
import { depthGlsl, depthUniforms, setDepth } from "./behind.ts";
import { canvasGlsl } from "./canvas.ts";
import { type FogAt, fogGlsl, fogUniforms, setFogUniforms } from "./fog.ts";
import { fullScreen, program, shaders } from "./program.ts";
import type { Target } from "./target.ts";

const fragment = `#version 300 es
precision highp float;
out vec4 color;
${canvasGlsl}
${depthGlsl}
${fogGlsl}
void main() {
  ivec2 at = ivec2(gl_FragCoord.xy);
  if (emptyAt(at)) discard;
  vec4 place = placeAt(at);
  color = vec4(onCanvas(fogColor), fogOver(place.w, place.xyz));
}`;

const sources = shaders(fullScreen, fragment);

export class FogPass {
  private readonly program: WebGLProgram;
  private readonly uniforms: Record<string, WebGLUniformLocation | null>;
  private readonly nothing: WebGLVertexArrayObject;

  constructor(private readonly gl: WebGL2RenderingContext) {
    this.program = program(gl, sources);
    this.uniforms = Object.fromEntries(
      [...depthUniforms, ...fogUniforms].map((name) => [
        name,
        gl.getUniformLocation(this.program, name),
      ]),
    );
    this.nothing = gl.createVertexArray();
  }

  /** Lays the fog over what is drawn into `target`, by the copy of its depth. */
  draw(viewProjection: mat4, target: Target, fog: FogAt): void {
    const { gl } = this;
    gl.useProgram(this.program);
    setDepth(gl, this.uniforms, target, viewProjection);
    setFogUniforms(gl, this.uniforms, fog);
    gl.bindVertexArray(this.nothing);
    gl.disable(gl.DEPTH_TEST);
    gl.enable(gl.BLEND);
    gl.blendFunc(gl.SRC_ALPHA, gl.ONE_MINUS_SRC_ALPHA);
    gl.drawArrays(gl.TRIANGLES, 0, 3);
    gl.enable(gl.DEPTH_TEST);
    gl.bindVertexArray(null);
  }

  dispose(): void {
    this.gl.deleteVertexArray(this.nothing);
  }
}
