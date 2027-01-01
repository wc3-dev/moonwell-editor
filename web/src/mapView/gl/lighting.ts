/**
 * How the view lights the ground, cliffs and models by the map's lights at an hour (the core's DayLights).
 * Classic is the game's fixed-function lighting: the texture times the ambient light plus the light's colour by how
 * much the surface faces it, at most 1; for the ground and cliffs worked out at each vertex and blended between them, as
 * the game does (seen in 3.0.1). HD and Definitive Edition work in linear colour as the game's shaders do (read in
 * 3.0.1, and measured against it): the environment map's light (sky.ts), as bright as it is but its hue drawn toward the
 * sun's, all of it where the sun shines and the light's small `sky` part elsewhere; the sun's glint and the mirrored sky
 * by the surface's roughness and metal; and a last shift of the colours.
 */
import type { mat4 } from "gl-matrix";
import type { SceneLight } from "../../bridge/index.ts";
import { canvasGlsl, srgbGlsl } from "./canvas.ts";
import { type Dark, darkGlsl, darkUniforms, setDarkUniforms } from "./dark.ts";
import { type FogAt, fogGlsl, fogUniforms, setFogUniforms } from "./fog.ts";
import { type Overlay, overlayGlsl, overlayUniforms, setOverlayUniforms } from "./overlay.ts";
import { type SkyMaps, skyTurn } from "./sky.ts";
import { bindTexture, type UniformsIn } from "./uniforms.ts";

/** The sun's shadow map (see shadows.ts) and the sun's view it was drawn in; `on` false draws no shadows. */
export type Shadow = { texture: WebGLTexture; matrix: mat4; on: boolean };

/** What the light is for: the terrain (ground and cliffs) or the units (every placed thing's model). */
export type Lit = "terrain" | "units";

/**
 * How bright the environment map's light counts, by what is lit: the game's terrain shaders take two fifths of its
 * brightness, though all of its hue.
 */
const skyGain: Record<Lit, number> = { terrain: 0.4, units: 1 };

/** The light as the shaders take it. */
export type Lighting = {
  /** Toward the light, a unit vector. */
  toward: [number, number, number];
  color: [number, number, number];
  ambient: [number, number, number];
  /** Whether to light in linear colour by the sky (HD and Definitive Edition). */
  pbr: boolean;
  /** The environment map's cubes; null in Classic. */
  sky: SkyMaps | null;
  /** The table of what a surface mirrors (mirrored.ts); null in Classic. */
  mirrored: WebGLTexture | null;
  /** The turn from the map to the cubes (see skyTurn), how strong the sky is out of the sun, and how bright it counts. */
  skyTurn: Float32Array;
  skyStrength: number;
  skyGain: number;
  /** Where the camera's eye is, for what a surface mirrors. */
  eye: ArrayLike<number>;
  /** The sun's shadows, set for each frame; null before the first. */
  shadow: Shadow | null;
  /** The baked shadows and the dark outside the playable area, on the ground and cliffs; null for none. */
  dark: Dark | null;
  /** Off (the view's lighting layer): every texture at its full brightness. */
  unlit: boolean;
  /** The frame's fog, null for none. */
  fog: FogAt | null;
  /** The grid and pathing painted on the surfaces; null for none. */
  overlay: Overlay | null;
  /** Ground, cliffs and models as the lines of their triangles. */
  wireframe: boolean;
};

/** A light from the scene for what it lights; `pbr` in HD and Definitive Edition, which light by the sky too. */
export function lighting(light: SceneLight, pbr: boolean, lit: Lit): Lighting {
  const length = Math.hypot(...light.toward) || 1;
  const toward = light.toward.map((part) => part / length) as [number, number, number];
  return {
    toward,
    color: [...light.color] as [number, number, number],
    ambient: [...light.ambient] as [number, number, number],
    pbr,
    sky: null,
    mirrored: null,
    skyTurn: skyTurn(toward),
    skyStrength: light.sky,
    skyGain: skyGain[lit],
    eye: [0, 0, 0],
    shadow: null,
    dark: null,
    unlit: false,
    fog: null,
    overlay: null,
    wireframe: false,
  };
}

/**
 * `vec3 steepened(vec3 normal)`, for a vertex shader: the way the ground or a cliff faces for HD's and Definitive
 * Edition's light, which the game makes more of every slope.
 */
export const steepenedGlsl = `
vec3 steepened(vec3 normal) {
  vec3 n = normalize(normal);
  return normalize(vec3(n.xy, mix(n.z, pow(abs(n.z), 8.0), max(n.z, 0.0))));
}`;

/** The uniforms `litGlsl` reads. */
export const lightingUniforms = [
  "lightToward",
  "lightColor",
  "lightAmbient",
  "skyLight",
  "skyMirror",
  "mirrored",
  "skyTurn",
  "skyStrength",
  "skyGain",
  "eye",
  "pbr",
  "shadowMap",
  "shadowMatrix",
  "shadowed",
  "unlit",
  ...darkUniforms,
  ...fogUniforms,
  ...overlayUniforms,
] as const;

/** The texture unit the shadow map is bound to, in every program that lights. */
const shadowUnit = 7;

/** The texture units the environment map's cubes are bound to, in every program that lights. */
const skyUnits = { light: 11, mirror: 12 };

/** The texture unit the table of mirrored.ts is bound to, in every program that lights. */
const mirroredUnit = 13;

/** How many mipmaps up the mirrored sky of the roughest surface lies (measured in 3.0.1 on four tilesets). */
const roughest = 9;

/**
 * `vec3 vertexLight(vec3 normal)`, for a vertex shader: Classic's light on a vertex facing `normal` (see `litTerrain`).
 * `vec3 vertexLit(vec3 rgb, vec3 normal)`: a colour in it, cut off at white only once it is lit.
 */
export const vertexLightGlsl = `
uniform vec3 lightToward;
uniform vec3 lightColor;
uniform vec3 lightAmbient;
vec3 vertexLight(vec3 normal) {
  return clamp(lightAmbient + lightColor * max(dot(normalize(normal), lightToward), 0.0), 0.0, 1.0);
}
vec3 vertexLit(vec3 rgb, vec3 normal) {
  return clamp(rgb * (lightAmbient + lightColor * max(dot(normalize(normal), lightToward), 0.0)), 0.0, 1.0);
}`;

/**
 * `vec3 litTerrain(vec3 rgb, vec3 light, vec3 shade)`: Classic's light on the ground's and cliffs' colour, `light` the
 * vertices' (see `vertexLight`), with dark.ts's dark at `shade`, which is lit too there (seen in 3.0.1);
 * `vec3 litBySky(vec3 rgb, float rough, float metal, vec3 n, vec3 world)`: HD's and Definitive Edition's light on a
 * linear colour, linear; `vec3 litRough(vec3 rgb, vec3 n, vec3 world)`: the same on what is rough all over;
 * `vec3 shown(vec3 rgb, vec3 world)`: a lit colour as it goes on the screen, in the fog, its linear colour made sRGB,
 * with the last shift of the colours; `vec3 shownPlain(vec3 rgb, vec3 world)`: without it, as the game's water is;
 * `vec3 shifted(vec3 rgb)`: that shift alone;
 * `float terrainBias()`: the mipmap bias the ground's and cliffs' textures are read with;
 * `float sunlit(vec3 world)`: how much of the sun reaches a point, 0 in shadow, 1 in the sun or outside the map.
 * With them come canvas.ts's, dark.ts's, fog.ts's and overlay.ts's functions.
 */
export const litGlsl = `
precision highp sampler2DShadow;
uniform vec3 lightToward;
uniform vec3 lightColor;
uniform vec3 lightAmbient;
uniform samplerCube skyLight;
uniform samplerCube skyMirror;
uniform highp sampler2D mirrored;
uniform mat3 skyTurn;
uniform float skyStrength;
uniform float skyGain;
uniform vec3 eye;
uniform bool pbr;
uniform sampler2DShadow shadowMap;
uniform mat4 shadowMatrix;
uniform bool shadowed;
uniform bool unlit;
${canvasGlsl}
${srgbGlsl}
${darkGlsl}
${fogGlsl}
${overlayGlsl}
// How much of the sun gets past what is around a place is the mean of nine reads, a texel apart. Each blends two by two texels, so that
// along each side they weigh four, which two reads do as well: each lies where the card blends its two texels by what those weigh.
// For a place \`at\` texels after the middle of the first: what the first read weighs of the three, and where both lie.
float firstWeight(float at) {
  return 2.0 - fract(at);
}
float firstRead(float at) {
  return floor(at) - 0.5 + 1.0 / firstWeight(at);
}
float secondRead(float at) {
  return floor(at) + 1.5 + fract(at) / (3.0 - firstWeight(at));
}
float sunlit(vec3 world) {
  if (!shadowed) return 1.0;
  vec4 p = shadowMatrix * vec4(world, 1.0);
  vec3 s = p.xyz / p.w * 0.5 + 0.5;
  if (any(lessThan(s, vec3(0.0))) || any(greaterThan(s, vec3(1.0)))) return 1.0;
  vec2 size = vec2(textureSize(shadowMap, 0));
  vec2 at = s.xy * size - 0.5;
  vec2 first = vec2(firstWeight(at.x), firstWeight(at.y));
  vec2 second = 3.0 - first;
  vec2 from = vec2(firstRead(at.x), firstRead(at.y)) / size;
  vec2 to = vec2(secondRead(at.x), secondRead(at.y)) / size;
  float z = s.z - 0.0004;
  return (first.x * first.y * texture(shadowMap, vec3(from, z))
    + second.x * first.y * texture(shadowMap, vec3(to.x, from.y, z))
    + first.x * second.y * texture(shadowMap, vec3(from.x, to.y, z))
    + second.x * second.y * texture(shadowMap, vec3(to, z))) / 9.0;
}
// The game's own short way from sRGB to linear, for the colours it does not take from a texture.
vec3 linearOf(vec3 c) {
  return c * (c * (c * 0.305306011 + 0.682171111) + 0.012522878);
}
float most(vec3 c) {
  return max(c.r, max(c.g, c.b));
}
// The light on a surface facing n, which has \`sun\` of the sun's.
vec3 lightOn(vec3 n, float sun) {
  vec3 sky = texture(skyLight, skyTurn * n).rgb;
  float bright = most(sky) * skyGain;
  float glare = most(lightColor);
  vec3 skyHue = sky / (bright + 0.001);
  vec3 sunHue = lightColor / (glare + 0.001);
  vec3 dark = bright * mix(skyHue, sunHue, 0.325) * (1.0 + glare) * skyStrength;
  vec3 light = bright * mix(skyHue, sunHue, 0.675) * (1.0 + glare);
  return mix(dark, light, sun) + lightAmbient;
}
// What a surface mirrors to the eye along v, where it mirrors \`shine\` of the light head on.
vec3 mirrorOn(vec3 shine, float rough, vec3 n, vec3 v, float sun) {
  float glare = most(lightColor);
  float across = dot(n, v);
  vec3 h = normalize(v + lightToward);
  float a = pow(rough, 4.0);
  float peak = dot(n, h);
  float spread = max(peak * peak * a + 1.0 - peak * peak, 1e-4);
  float k = (rough + 1.0) * (rough + 1.0) / 8.0;
  float hidden = (dot(n, lightToward) * (1.0 - k) + k) * (across * (1.0 - k) + k) * 4.0;
  vec3 glint = (shine + (1.0 - shine) * pow(clamp(1.0 - dot(h, v), 0.0, 1.0), 5.0))
    * (a / (3.14159 * spread * spread)) * clamp(1.0 / hidden, 0.0, 1.0);
  vec2 table = texture(mirrored, vec2(across, rough)).rg;
  vec3 sky = textureLod(skyMirror, skyTurn * reflect(-v, n), rough * ${roughest}.0).rgb;
  return (glint * sun * lightColor + (shine * table.x + table.y) * skyStrength)
    * (1.0 + glare) * sky * 3.14159;
}
// How rough a surface mirrors that turns by \`n\` from pixel to pixel: rougher, so that it does not glitter.
float unevened(float rough, vec3 n) {
  vec3 across = dFdx(n);
  vec3 up = dFdy(n);
  float turns = 2.0 * (dot(across, across) + dot(up, up));
  return sqrt(min(rough * rough + min(turns, 0.18), 1.0));
}
vec3 litBySky(vec3 rgb, float rough, float metal, vec3 n, vec3 world) {
  if (unlit) return rgb;
  float sun = max(dot(n, lightToward), 0.0) * sunlit(world);
  vec3 v = normalize(eye - world);
  return lightOn(n, sun) * rgb * (1.0 - metal)
    + mirrorOn(rgb * metal, unevened(clamp(rough, 0.0, 1.0) * 0.9 + 0.05, n), n, v, sun);
}
vec3 litRough(vec3 rgb, vec3 n, vec3 world) {
  if (unlit) return rgb;
  float sun = max(dot(n, lightToward), 0.0) * sunlit(world);
  return lightOn(n, sun) * rgb + mirrorOn(vec3(0.0), 1.0, n, normalize(eye - world), sun);
}
// Classic's textures are as sharp as in the game (seen in 3.0.1), which also keeps a cliff texture's next piece from
// showing as a line at the foot of a wall.
float terrainBias() {
  return pbr ? 0.0 : -1.0;
}
vec3 litTerrain(vec3 rgb, vec3 light, vec3 shade) {
  return unlit ? darkened(rgb, shade) : darkened(rgb, shade) * light;
}
vec3 shownPlain(vec3 rgb, vec3 world) {
  float fog = fogHere(world);
  return pbr ? srgbOf(mix(rgb, linearOf(fogColor), fog)) : mix(rgb, fogColor, fog);
}
vec3 shifted(vec3 rgb) {
  if (!pbr || unlit) return rgb;
  return vec3(dot(rgb, vec3(1.07, -0.06, -0.01)), dot(rgb, vec3(-0.03, 1.04, -0.01)),
    dot(rgb, vec3(-0.03, -0.06, 1.09)));
}
vec3 shown(vec3 rgb, vec3 world) {
  return shownPlain(shifted(rgb), world);
}`;

/** Sets `litGlsl`'s uniforms on the program in use. */
export function setLighting(
  gl: WebGL2RenderingContext,
  uniforms: UniformsIn<typeof lightingUniforms>,
  light: Lighting,
): void {
  gl.uniform3fv(uniforms.lightToward, light.toward);
  gl.uniform3fv(uniforms.lightColor, light.color);
  gl.uniform3fv(uniforms.lightAmbient, light.ambient);
  gl.uniformMatrix3fv(uniforms.skyTurn, false, light.skyTurn);
  gl.uniform1f(uniforms.skyStrength, light.skyStrength);
  gl.uniform1f(uniforms.skyGain, light.skyGain);
  gl.uniform3f(uniforms.eye, light.eye[0] ?? 0, light.eye[1] ?? 0, light.eye[2] ?? 0);
  // Cube samplers must never share a unit with another kind of texture, sky or not.
  gl.uniform1i(uniforms.skyLight, skyUnits.light);
  gl.uniform1i(uniforms.skyMirror, skyUnits.mirror);
  if (light.sky) {
    bindTexture(gl, skyUnits.light, light.sky.light, gl.TEXTURE_CUBE_MAP);
    bindTexture(gl, skyUnits.mirror, light.sky.mirror, gl.TEXTURE_CUBE_MAP);
  }
  gl.uniform1i(uniforms.mirrored, mirroredUnit);
  if (light.mirrored) {
    bindTexture(gl, mirroredUnit, light.mirrored);
  }
  gl.uniform1i(uniforms.pbr, light.pbr ? 1 : 0);
  // A sampler of shadows must always have a depth map to read, so a light without shadows keeps its stand-in bound.
  gl.uniform1i(uniforms.shadowed, light.shadow?.on ? 1 : 0);
  gl.uniform1i(uniforms.shadowMap, shadowUnit);
  gl.uniform1i(uniforms.unlit, light.unlit ? 1 : 0);
  setDarkUniforms(gl, uniforms, light.dark);
  setFogUniforms(gl, uniforms, light.fog);
  setOverlayUniforms(gl, uniforms, light.overlay);
  if (light.shadow) {
    gl.uniformMatrix4fv(uniforms.shadowMatrix, false, light.shadow.matrix);
    bindTexture(gl, shadowUnit, light.shadow.texture);
  }
}
