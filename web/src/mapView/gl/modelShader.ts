/**
 * The shader that draws a layer of a model (see models.ts), as the game's have it (read in 3.0.1). Its colour is its
 * texture's, the team's, or the team's glow, in its geoset's colour and its copy's tint.
 *
 * Classic lights it at each vertex, with the colour, so that is cut off at white only once it is lit.
 *
 * HD and Definitive Edition light it at each point in linear colour (lighting.ts). An HD layer has its normal map (as HiveWE has
 * it: the map's two channels the tangent and bitangent parts, the bitangent the normal across the tangent on the
 * tangent's fourth number's side), its roughness and metal, the team's colour where its ORM texture's alpha says, drawn
 * in hue more than in brightness, the light it gives off, the shade baked into some, and a colour of its own at its edges. A Classic layer among
 * them is rough all over and keeps its colours as they are. A face seen from behind is lit as its back in both, not in Classic.
 *
 * A model whose bones move, or face the camera, is moved by their poses, and its colours and texture go by its looks,
 * both read from the sampled frames (animation.ts, frames.ts), each copy at its own point of the loop, by its number.
 */
import { groundRules } from "../../bridge/index.ts";
import { blends } from "../model/layers.ts";
import { blendFogGlsl, glaringGlsl, shownGlsl } from "./blending.ts";
import { blockTiles } from "./dark.ts";
import { lightingUniforms, litGlsl, steepenedGlsl, vertexLightGlsl } from "./lighting.ts";
import { attributes, is, posedGlsl, posedUniforms, toldGlsl } from "./posed.ts";

const { tileSize } = groundRules;

/**
 * How much nearer things count than they are, by the square of how far they are, and the most: what blends, since a pool of
 * blood lies in the ground's own plane or a little under it, and shows; and what is solid, by next to nothing, so that floors
 * that lie on the ground do (both measured in 3.0.1, whose view ends at 5000).
 */
export const nearerBy = { blended: 1.65e-6, solid: 1.5e-8, most: 41 };

/** `float nearerDepth(float z, float w, float nearer)`: the depth of a corner as if it were nearer (see `nearerBy`). */
export const nearerGlsl = `
// One behind the camera keeps its own: the card goes evenly on to it from those before.
float nearerDepth(float z, float w, float nearer) {
  if (w <= 0.0) return z;
  float by = min(w * w * nearer, ${nearerBy.most.toFixed(1)});
  return (z - by) * w / (w - by);
}`;

/** How many normals a row of a cliff's joined normals holds. */
export const normalsAcross = 2048;

export const modelUniforms = [
  ...posedUniforms,
  "diffuse",
  "orm",
  "normalMap",
  "emissive",
  "normals",
  "vertices",
  "rim",
  "picking",
  ...lightingUniforms,
] as const;

export const modelVertex = `#version 300 es
precision highp float;
precision highp int;
precision highp sampler2D;
layout(location = ${attributes.normal}) in vec3 normal;
layout(location = ${attributes.coordinates}) in vec2 uv;
layout(location = ${attributes.tangent}) in vec4 tangent;
layout(location = ${attributes.moreCoordinates}) in vec2 moreUv;
uniform sampler2D normals;
uniform ivec2 vertices; // how many its geoset has, and the first of them
uniform bool unlit;
uniform bool pbr;
out vec2 vUv;
out vec2 vMoreUv;
out vec3 vNormal;
out vec4 vTangent;
out vec3 vWorld;
out vec3 vShade;
out vec3 vColor;
out vec3 vTeam;
out vec3 vLook; // alpha, the emissive map's light, the edges' colour
flat out float vNumber;
${posedGlsl(toldGlsl)}
${vertexLightGlsl}
${steepenedGlsl}
${nearerGlsl}
void main() {
  bool cliff = model.w != 0;
  vec3 n = normal;
  vec3 t = tangent.xyz;
  vec4 world = posed(n, t);
  vec4 own = framed(looks, part.x);
  vec4 look = framed(looks, part.y);
  vUv = moved(is(${is.second}) ? moreUv : uv);
  vMoreUv = moreUv;
  vLook = vec3(own.a * look.x * pace.y, look.yz);
  vWorld = world.xyz;
  // A cliff's team is the corner of the block it takes its shade from (see cliffBatches); its cells start a bit before it.
  vec2 block = copyTeam.xy;
  vShade = cliff ? vec3(clamp(world.xy, block - 4.0, block + ${blockTiles * tileSize - 4}.0), world.z) : vWorld;
  vNormal = n;
  if (is(${is.joined})) {
    int texel = int(copyNumber) * vertices.x + gl_VertexID - vertices.y;
    vNormal = normalize(texelFetch(normals, ivec2(texel % ${normalsAcross}, texel / ${normalsAcross}), 0).xyz);
  }
  vColor = own.rgb * copyTint;
  if (!pbr && cliff) vColor = vertexLight(vNormal);
  else if (!pbr) vColor = is(${is.unshaded}) || unlit ? clamp(vColor, 0.0, 1.0) : vertexLit(vColor, vNormal);
  if (pbr && cliff) vNormal = steepened(vNormal);
  vTangent = vec4(t, tangent.w);
  vTeam = copyTeam;
  vNumber = copyNumber;
  gl_Position = viewProjection * world;
  float nearer = is(${is.faded}) ? ${nearerBy.blended} : cliff ? 0.0 : ${nearerBy.solid};
  if (nearer > 0.0) gl_Position.z = nearerDepth(gl_Position.z, gl_Position.w, nearer);
}`;

export const modelFragment = `#version 300 es
precision highp float;
in vec2 vUv;
in vec2 vMoreUv;
in vec3 vNormal;
in vec4 vTangent;
in vec3 vWorld;
in vec3 vShade;
in vec3 vColor;
in vec3 vTeam;
in vec3 vLook;
flat in float vNumber;
uniform sampler2D diffuse;
uniform sampler2D orm;
uniform sampler2D normalMap;
uniform sampler2D emissive;
uniform highp ivec4 model;
uniform highp ivec4 part;
uniform vec4 rim; // the colour of its edges, and how much of the team's that takes
uniform bool picking;
layout(location = 0) out vec4 color;
layout(location = 1) out vec4 way; // the way it faces (target.ts)
bool is(int what) {
  return (part.w & what) != 0;
}
${litGlsl}
${blendFogGlsl}
${glaringGlsl}
${shownGlsl}
// Whether the mouse finds a layer here, by its texture: how faint all of it is does not count. Only what is mixed in and what is
// added have an alpha.
bool found(int blend, float alpha, float least, float most) {
  if (blend == ${blends.blend}) return alpha >= 0.5;
  if (blend == ${blends.modulate} || blend == ${blends.modulate2x}) alpha = 1.0;
  return alpha * shown(blend, least, most) >= 0.1;
}
// A linear colour drawn toward the team's, as far as \`much\` says, in hue as far as \`hue\` does.
vec3 toward(vec3 rgb, vec3 team, float hue, float much) {
  float bright = most(rgb);
  float glare = most(team);
  return mix(rgb / (bright + 0.001), team / (glare + 0.001), hue) * (bright + much * (min(bright, glare) - bright));
}
vec3 inFog(vec3 rgb, vec3 fogged) {
  return blendFogged(part.z, rgb, fogged, is(${is.unfogged}) ? 0.0 : fogHere(vWorld));
}
vec3 classic(vec4 texel) {
  if (model.w != 0) return inFog(litTerrain(texel.rgb, vColor, vShade), fogColor);
  return inFog(thingDarkened(texel.rgb * vColor, vWorld), fogColor);
}
// HD's and Definitive Edition's, linear; \`edge\` is how strong the edges' colour is here.
vec3 inLight(vec4 texel, vec3 n, float edge) {
  bool cliff = model.w != 0;
  bool unshaded = is(${is.unshaded});
  vec3 team = linearOf(vTeam);
  vec3 rgb = texel.rgb;
  if (!is(${is.hd})) return thingOutside((unshaded ? rgb : litRough(rgb, n, vWorld)) * linearOf(vColor), vWorld);
  vec4 finish = is(${is.glossy}) ? texture(orm, vUv) : vec4(1.0, 0.9, 0.0, 0.0);
  if (!cliff) rgb = toward(rgb, team, sqrt(finish.a), 0.95 * finish.a * finish.a);
  vec3 shaded = unshaded ? rgb : litBySky(rgb, finish.g, finish.b, n, vWorld);
  if (is(${is.baked}) && !unlit) shaded *= texture(orm, vMoreUv).r;
  if (is(${is.glowing}) && !unlit) {
    vec3 light = texture(emissive, vUv).rgb;
    shaded += mix(light, light * team, finish.a) * vLook.y;
  }
  if (cliff) return shifted(outside(shaded, vWorld));
  shaded *= linearOf(vColor);
  if (edge > 0.0) shaded = mix(shaded, toward(rim.rgb, team, rim.a, rim.a * rim.a), edge);
  return shifted(thingOutside(shaded, vWorld));
}
void main() {
  if (vLook.x < 0.01) discard;
  bool cliff = model.w != 0;
  bool hd = is(${is.hd});
  int blend = part.z;
  vec4 texel = is(${is.team}) ? vec4(1.0) : texture(diffuse, vUv, cliff ? terrainBias() : 0.0);
  if (is(${is.glow})) texel.rgb = vec3(most(texel.rgb));
  if (is(${is.team | is.glow})) texel.rgb *= pbr ? linearOf(vTeam) : vTeam;
  if (blend == ${blends.key} && texel.a < 0.75) discard;
  float alpha = texel.a * vLook.x;
  if (picking) {
    if (blend > ${blends.key} && !found(blend, texel.a, leastOf(texel.rgb), most(texel.rgb))) discard;
    uint number = cliff ? 0u : uint(vNumber + 0.5); // a cliff cannot be picked
    color = vec4(float(number & 255u), float((number >> 8) & 255u), float((number >> 16) & 255u), 255.0) / 255.0;
    return;
  }
  vec3 shaded;
  if (pbr) {
    vec3 n = normalize(gl_FrontFacing ? vNormal : -vNormal);
    if (is(${is.mapped})) {
      vec3 t = normalize(vTangent.xyz - dot(vTangent.xyz, n) * n);
      vec3 b = cross(n, t) * vTangent.w;
      vec2 xy = texture(normalMap, vUv).rg * 2.0 - 1.0;
      n = normalize(t * xy.x + b * xy.y + n * sqrt(max(1.0 - dot(xy, xy), 0.0)));
    }
    way = vec4(n * 0.5 + 0.5, 1.0);
    float aside = 1.0 - clamp(dot(n, normalize(eye - vWorld)), 0.0, 1.0);
    float edge = hd ? aside * aside * vLook.z : 0.0;
    alpha = clamp(alpha + texel.a * edge, 0.0, 1.0);
    shaded = inFog(inLight(texel, n, edge), linearOf(fogColor));
    shaded = srgbOf(hd ? shaded : glaring(blend, shaded, alpha));
  } else {
    shaded = classic(texel);
  }
  // Only a cliff is part of the surface the grid and pathing lie on.
  if (cliff) shaded = overlaid(shaded, vWorld);
  color = vec4(onCanvas(shaded), is(${is.faded}) || blend > ${blends.key} ? alpha : 1.0);
}`;
