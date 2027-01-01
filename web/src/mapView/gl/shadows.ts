/**
 * The sun's shadows in HD and Definitive Edition (World Editor draws them at noon, seen 2026-10-29): how far the
 * ground, cliffs and models are from the sun, drawn into a depth texture around what the camera looks at before each
 * frame; a surface the sun cannot see from there loses the sun's light (see `litGlsl`). Classic draws none this way.
 */
import { mat4, vec3 } from "gl-matrix";
import type { MapRect } from "../../bridge/index.ts";
import { eye, type View } from "../camera.ts";
import { smooth } from "./sampling.ts";

/** How far the shadows reach at least, and at most for a camera near the ground, where they would be too coarse else. */
const reaches = { least: 800, near: 7000 };

/** How far all of a map reaches from its middle, by half its longer side: to its corners, as slanted as the sun can see them. */
const slant = 1.5;

/** The ground that has shadows: its middle, and how far either side of that they reach. */
export type Shadowed = { middle: [x: number, y: number, z: number]; reach: number };

/**
 * The ground that has shadows for a camera: the more the further it is over the ground, and from high up all of the map. The middle is
 * where the camera looks at the ground, or where that is far ahead or nowhere, as it is from low over the ground, a point before it
 * that is near enough for what stands by the camera to have its shadow too.
 * @param ground How high the ground is where the camera looks, which can be at a point in the air.
 * @param map The map's edges.
 */
export function shadowed(view: View, ground: number, map: MapRect): Shadowed {
  const { distance, yaw, pitch } = view;
  const [x = 0, y = 0, z = 0] = eye(view);
  const height = Math.max(z - ground, 0);
  const { least, near } = reaches;
  const reach = Math.max(least, Math.min(distance * 1.6, near), height * 1.6);
  const all = (Math.max(map.right - map.left, map.top - map.bottom) / 2) * slant;
  if (reach >= all) {
    return { middle: [(map.left + map.right) / 2, (map.bottom + map.top) / 2, ground], reach: all };
  }
  const meets = pitch > 0 && height > 0 ? height / Math.tan(pitch) : Number.POSITIVE_INFINITY;
  const ahead = Math.min(meets, reach * 0.9);
  return { middle: [x + Math.sin(yaw) * ahead, y + Math.cos(yaw) * ahead, ground], reach };
}

/** How far above the target the sun's view starts, so tall models and cliffs nearer the sun still cast. */
const above = 3000;

/**
 * The sun's view and projection: looking along the light from `toward` (a unit vector toward the sun), square on
 * `target`, `reach` either side of it.
 */
export function sunView(
  target: [number, number, number],
  toward: [number, number, number],
  reach: number,
): mat4 {
  const depth = above + reach;
  const eye = vec3.scaleAndAdd(vec3.create(), target, toward, depth);
  // Up is north unless the sun looks straight along it.
  const up: [number, number, number] = Math.abs(toward[1]) > 0.99 ? [1, 0, 0] : [0, 1, 0];
  const look = mat4.lookAt(mat4.create(), eye, target, up);
  const projection = mat4.ortho(mat4.create(), -reach, reach, -reach, reach, 0, depth * 2);
  return mat4.multiply(mat4.create(), projection, look);
}

/** The depth texture the sun's view is drawn into, and its framebuffer. */
export class ShadowMap {
  readonly texture: WebGLTexture;
  readonly size: number;
  private readonly frame: WebGLFramebuffer;

  /** A map `size` texels square; a 1 by 1 map draws nothing and stands in where no map is drawn. */
  constructor(
    private readonly gl: WebGL2RenderingContext,
    size: number,
  ) {
    this.size = Math.min(size, gl.getParameter(gl.MAX_TEXTURE_SIZE) as number);
    this.texture = gl.createTexture();
    gl.bindTexture(gl.TEXTURE_2D, this.texture);
    gl.texStorage2D(gl.TEXTURE_2D, 1, gl.DEPTH_COMPONENT24, this.size, this.size);
    smooth(gl);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_COMPARE_MODE, gl.COMPARE_REF_TO_TEXTURE);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_COMPARE_FUNC, gl.LEQUAL);
    this.frame = gl.createFramebuffer();
    gl.bindFramebuffer(gl.FRAMEBUFFER, this.frame);
    gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.DEPTH_ATTACHMENT, gl.TEXTURE_2D, this.texture, 0);
    gl.drawBuffers([gl.NONE]);
    gl.readBuffer(gl.NONE);
    gl.bindFramebuffer(gl.FRAMEBUFFER, null);
  }

  /** How far around a point what says whether it is in shadow lies, a few of the map's texels, where it reaches so far (see `litGlsl`). */
  blur(reach: number): number {
    return 16 + (4 * 2 * reach) / this.size;
  }

  /** Starts drawing the sun's view: depth only, pushed back a little so a surface does not shadow itself. */
  begin(): void {
    const { gl } = this;
    gl.bindFramebuffer(gl.FRAMEBUFFER, this.frame);
    gl.viewport(0, 0, this.size, this.size);
    gl.clear(gl.DEPTH_BUFFER_BIT);
    gl.colorMask(false, false, false, false);
    gl.enable(gl.POLYGON_OFFSET_FILL);
    gl.polygonOffset(2, 4);
  }

  end(): void {
    const { gl } = this;
    gl.disable(gl.POLYGON_OFFSET_FILL);
    gl.colorMask(true, true, true, true);
    gl.bindFramebuffer(gl.FRAMEBUFFER, null);
  }

  dispose(): void {
    this.gl.deleteFramebuffer(this.frame);
    this.gl.deleteTexture(this.texture);
  }
}
