/**
 * How the view lights the ground, cliffs and models by the tileset's light at noon (DayLights on the app's side).
 * Classic is the game's fixed-function lighting: the texture times the ambient light plus the light's colour by how
 * much the surface faces it, at most 1; for the ground and cliffs worked out at each vertex and blended between them, as
 * the game does (seen in 3.0.1). HD and Definitive Edition work in linear colour, with the environment map's
 * sky as the ambient light, each face's colour by how much the surface faces it; the sun and sky are scaled so the
 * ground and models look as World Editor's do (Sven's screenshots of Lost Temple, 2026-10-29: the flat ground about 0.8
 * of its texture in sRGB, an ice troll brighter than that, a shadow about a fifth of the lit ground's light and bluer).
 * The scales are the view's call, not the game's.
 */
import type { mat4 } from "gl-matrix";
import type { SceneLight } from "../scene.ts";
import { type FogAt, fogGlsl, fogUniforms, setFogUniforms } from "./fog.ts";
import { type Overlay, overlayGlsl, overlayUniforms, setOverlayUniforms } from "./overlay.ts";

/** The sun's shadow map (see shadows.ts) and the sun's view it was drawn in; `on` false draws no shadows. */
export type Shadow = { texture: WebGLTexture; matrix: mat4; on: boolean };

/** The shadows World Editor baked into a map for Classic (war3map.shd), and the ground they cover. */
export type BakedShadows = {
  texture: WebGLTexture;
  origin: [number, number];
  reach: [number, number];
};

/** How much of the light a baked shadow takes away (measured in 3.0.1). */
const bakedShade = 0.46;

/** How much of its light a tile outside the playable area keeps (the view's call). */
export const outsideDim = 0.55;

/** What the light is for: the terrain (ground and cliffs) or the units (every placed thing's model). */
export type Lit = "terrain" | "units";

/** How much of the light's colour and of the sky's HD and Definitive Edition take, by what is lit (by eye). */
export const scales: Record<Lit, { sun: number; sky: number }> = {
  terrain: { sun: 0.57, sky: 0.17 },
  units: { sun: 0.75, sky: 0.4 },
};

/** The light as the shaders take it. */
export type Lighting = {
  /** Toward the light, a unit vector. */
  toward: [number, number, number];
  colour: [number, number, number];
  ambient: [number, number, number];
  /** The sky along +x, -x, +y, -y, +z and -z, linear and scaled; zeros in Classic. */
  sky: Float32Array;
  /** Whether to light in linear colour by the sky (HD and Definitive Edition). */
  pbr: boolean;
  /** The sun's shadows, set for each frame; null before the first. */
  shadow: Shadow | null;
  /** The baked shadows on the ground and cliffs; null for none (HD and Definitive Edition, the shadows layer off). */
  baked: BakedShadows | null;
  /** Off (the view's lighting layer): every texture at its full brightness. */
  unlit: boolean;
  /** The frame's fog, null for none. */
  fog: FogAt | null;
  /** The grid and pathing painted on the surfaces; null for none. */
  overlay: Overlay | null;
  /** Ground, cliffs and models as the lines of their triangles. */
  wireframe: boolean;
};

const linear = (srgb: number) => srgb ** 2.2;

/** A light from the scene for what it lights, with the sky (18 sRGB numbers) when the mode has one. */
export function lighting(light: SceneLight, sky: readonly number[], lit: Lit): Lighting {
  const pbr = sky.length === 18;
  const length = Math.hypot(...light.toward) || 1;
  const { sun: sunScale, sky: skyScale } = scales[lit];
  const scale = pbr ? sunScale : 1;
  return {
    toward: light.toward.map((part) => part / length) as [number, number, number],
    colour: light.colour.map((part) => part * scale) as [number, number, number],
    ambient: [...light.ambient] as [number, number, number],
    sky: pbr ? Float32Array.from(sky, (part) => linear(part) * skyScale) : new Float32Array(18),
    pbr,
    shadow: null,
    baked: null,
    unlit: false,
    fog: null,
    overlay: null,
    wireframe: false,
  };
}

/** The uniforms `litGlsl` reads. */
export const lightingUniforms = [
  "lightToward",
  "lightColour",
  "lightAmbient",
  "sky",
  "pbr",
  "shadowMap",
  "shadowMatrix",
  "shadowed",
  "baked",
  "bakedOrigin",
  "bakedReach",
  "unlit",
  ...fogUniforms,
  ...overlayUniforms,
];

/** The texture unit the shadow map is bound to, in every program that lights. */
const shadowUnit = 7;
/** The texture unit the baked shadows are bound to, in every program that lights. */
const bakedUnit = 10;

/** `vec3 vertexLight(vec3 normal)`, for a vertex shader: Classic's light on a vertex facing `normal` (see `litTerrain`). */
export const vertexLightGlsl = `
uniform vec3 lightToward;
uniform vec3 lightColour;
uniform vec3 lightAmbient;
vec3 vertexLight(vec3 normal) {
  return clamp(lightAmbient + lightColour * max(dot(normalize(normal), lightToward), 0.0), 0.0, 1.0);
}`;

/**
 * `vec3 lit(vec3 rgb, vec3 normal, vec3 world)`: an sRGB colour lit on a surface at `world` facing `normal`;
 * `vec3 litTerrain(vec3 rgb, vec3 normal, vec3 light, vec3 world)`: the same for the ground and cliffs, by `light`, the
 * vertices' (see `vertexLight`), in Classic, less in the map's baked shadows;
 * `float terrainBias()`: the mipmap bias their textures are read with;
 * `vec3 skyAt(vec3 d)`: the sky seen along a unit vector, linear (each face's colour by how much `d` points at it);
 * `float sunlit(vec3 world)`: how much of the sun reaches a point, 0 in shadow, 1 in the sun or outside the map.
 * With them come fog.ts's and overlay.ts's functions, which the surfaces put on top.
 */
export const litGlsl = `
precision highp sampler2DShadow;
uniform vec3 lightToward;
uniform vec3 lightColour;
uniform vec3 lightAmbient;
uniform vec3 sky[6];
uniform bool pbr;
uniform sampler2DShadow shadowMap;
uniform mat4 shadowMatrix;
uniform bool shadowed;
uniform sampler2D baked;
uniform vec2 bakedOrigin;
uniform vec2 bakedReach; // 0 for no baked shadows
uniform bool unlit;
${fogGlsl}
${overlayGlsl}
float sunlit(vec3 world) {
  if (!shadowed) return 1.0;
  vec4 p = shadowMatrix * vec4(world, 1.0);
  vec3 s = p.xyz / p.w * 0.5 + 0.5;
  if (any(lessThan(s, vec3(0.0))) || any(greaterThan(s, vec3(1.0)))) return 1.0;
  vec2 texel = 1.0 / vec2(textureSize(shadowMap, 0));
  float sum = 0.0;
  for (int x = -1; x <= 1; x++) {
    for (int y = -1; y <= 1; y++) sum += texture(shadowMap, vec3(s.xy + vec2(x, y) * texel, s.z - 0.0004));
  }
  return sum / 9.0;
}
vec3 skyAt(vec3 d) {
  vec3 d2 = d * d;
  return d2.x * (d.x >= 0.0 ? sky[0] : sky[1]) + d2.y * (d.y >= 0.0 ? sky[2] : sky[3])
    + d2.z * (d.z >= 0.0 ? sky[4] : sky[5]);
}
vec3 lit(vec3 rgb, vec3 normal, vec3 world) {
  if (unlit) return rgb;
  vec3 n = normalize(normal);
  float facing = max(dot(n, lightToward), 0.0) * sunlit(world);
  if (!pbr) return rgb * clamp(lightAmbient + lightColour * facing, 0.0, 1.0);
  vec3 light = lightColour * facing + skyAt(n) + lightAmbient;
  return pow(pow(rgb, vec3(2.2)) * light, vec3(1.0 / 2.2));
}
// The mipmap bias of the ground's and cliffs' textures: Classic's are as sharp as in the game (seen in 3.0.1), which also
// keeps a cliff texture's next piece from showing as a line at the foot of a wall.
float terrainBias() {
  return pbr ? 0.0 : -1.0;
}
vec3 litTerrain(vec3 rgb, vec3 normal, vec3 light, vec3 world) {
  vec3 seen = pbr || unlit ? lit(rgb, normal, world) : rgb * light;
  if (bakedReach.x > 0.0) seen *= 1.0 - texture(baked, (world.xy - bakedOrigin) / bakedReach).r * ${bakedShade};
  return seen;
}`;

/** Sets `litGlsl`'s uniforms on the program in use. */
export function setLighting(
  gl: WebGL2RenderingContext,
  uniforms: Record<string, WebGLUniformLocation | null>,
  light: Lighting,
): void {
  gl.uniform3fv(uniforms.lightToward ?? null, light.toward);
  gl.uniform3fv(uniforms.lightColour ?? null, light.colour);
  gl.uniform3fv(uniforms.lightAmbient ?? null, light.ambient);
  gl.uniform3fv(uniforms.sky ?? null, light.sky);
  gl.uniform1i(uniforms.pbr ?? null, light.pbr ? 1 : 0);
  // A sampler of shadows must always have a depth map to read, so a light without shadows keeps its stand-in bound.
  gl.uniform1i(uniforms.shadowed ?? null, light.shadow?.on ? 1 : 0);
  gl.uniform1i(uniforms.shadowMap ?? null, shadowUnit);
  gl.uniform1i(uniforms.unlit ?? null, light.unlit ? 1 : 0);
  gl.uniform1i(uniforms.baked ?? null, bakedUnit);
  gl.uniform2fv(uniforms.bakedReach ?? null, light.baked?.reach ?? [0, 0]);
  if (light.baked) {
    gl.uniform2fv(uniforms.bakedOrigin ?? null, light.baked.origin);
    gl.activeTexture(gl.TEXTURE0 + bakedUnit);
    gl.bindTexture(gl.TEXTURE_2D, light.baked.texture);
  }
  setFogUniforms(gl, uniforms, light.fog);
  setOverlayUniforms(gl, uniforms, light.overlay);
  if (light.shadow) {
    gl.uniformMatrix4fv(uniforms.shadowMatrix ?? null, false, light.shadow.matrix);
    gl.activeTexture(gl.TEXTURE0 + shadowUnit);
    gl.bindTexture(gl.TEXTURE_2D, light.shadow.texture);
  }
}
