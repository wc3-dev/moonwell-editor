import { vec4 } from "gl-matrix";
import { describe, expect, it } from "vitest";
import { viewProjection } from "../camera.ts";
import { blends } from "../model/layers.ts";
import { modelFragment, modelVertex, nearerBy } from "./modelShader.ts";
import { glslFunction } from "./testing.ts";

describe("how near a model counts as being", () => {
  const nearerDepth = glslFunction(modelVertex, "nearerDepth");
  /** A corner on the card, as the shader has it. */
  const nearer = ([x = 0, y = 0, z = 0, w = 0]: vec4, by: number): vec4 => [
    x,
    y,
    Number(nearerDepth(z, w, by)),
    w,
  ];

  it.each([nearerBy.solid, nearerBy.blended])(
    "cuts off nothing of what reaches from before the camera to behind it (%d)",
    (by) => {
      const near = { x: 0, y: 0, z: 0, distance: 200, yaw: 0, pitch: 0.98 };
      const camera = viewProjection(near, 640, 480);
      const at = (y: number) => vec4.transformMat4(vec4.create(), [0, y, 0, 1], camera);
      // A floor's edge from 2000 before what the camera looks at to 2000 behind that: halfway is that very point.
      const middle = vec4.lerp(vec4.create(), nearer(at(2000), by), nearer(at(-2000), by), 0.5);
      expect(Math.abs(middle[2])).toBeLessThanOrEqual(middle[3]);
    },
  );

  it("is a little nearer than it is where it blends, also seen from straight above in a picture", () => {
    const [z, w] = [1500, 1650];
    const depth = Number(nearerDepth(z, w, nearerBy.blended)) / w;
    expect(depth).toBeLessThan(z / w);
    expect(depth).toBeGreaterThan(z / w - 0.001);
    expect(nearerDepth(0.5, 1, nearerBy.blended)).toBeCloseTo(0.5 - nearerBy.blended / 2, 9);
  });
});

describe("where the mouse finds what blends", () => {
  const found = glslFunction(modelFragment, "found", ["shown"]);
  const [clear, whole] = [0, 1];
  const [black, white] = [
    [0, 0],
    [1, 1],
  ];

  it("goes by the picture of what is mixed in, not by how faint all of it is", () => {
    expect(found(blends.blend, whole, 0, 1)).toBe(true);
    expect(found(blends.blend, clear, 0, 1)).toBe(false);
    expect(found(blends.blend, whole, ...black)).toBe(true);
    // Only what the picture says is asked for: the shader has the geoset's and the layer's own alpha in `alpha`.
    expect(modelFragment).toContain("!found(blend, texel.a, leastOf(texel.rgb), most(texel.rgb))");
  });

  it("is not where the black of a glow or the white of a shade shows nothing", () => {
    for (const adds of [blends.add, blends.addAlpha]) {
      expect(found(adds, whole, ...black)).toBe(false);
      expect(found(adds, whole, 0, 0.5)).toBe(true);
      expect(found(adds, clear, ...white)).toBe(false);
    }
    // What multiplies does so whatever its alpha.
    expect(found(blends.modulate, whole, ...white)).toBe(false);
    expect(found(blends.modulate, clear, 0.2, 1)).toBe(true);
    expect(found(blends.modulate2x, whole, 0.5, 0.5)).toBe(false);
    expect(found(blends.modulate2x, whole, ...white)).toBe(true);
  });
});
