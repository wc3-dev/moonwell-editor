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
 * both read from textures of the sampled frames (animation.ts), each copy at its own point of the loop, by its number.
 */
import { groundRules } from "../../bridge/index.ts";
import { blends } from "../model/layers.ts";
import { facing } from "../model/nodes.ts";
import { blendFogGlsl, glaringGlsl } from "./blending.ts";
import { blockTiles } from "./dark.ts";
import { lightingUniforms, litGlsl, steepenedGlsl, vertexLightGlsl } from "./lighting.ts";

const { tileSize } = groundRules;

/** What gives a layer its colour: a texture, the team's colour, or a texture's brightness in the team's colour. */
export const paints = { texture: 0, team: 1, glow: 2 };

/**
 * How much nearer things count than they are, by the square of how far they are, and the most: what blends, since a pool of
 * blood lies in the ground's own plane or a little under it, and shows; and what is solid, by next to nothing, so that floors
 * that lie on the ground do (both measured in 3.0.1, whose view ends at 5000).
 */
export const nearerBy = { blended: 1.65e-6, solid: 1.5e-8, most: 41 };

/** How many normals a row of a cliff's joined normals holds. */
export const normalsAcross = 2048;

/** The places of a copy's data and a vertex's among the attributes. */
export const attributes = {
  position: 0,
  normal: 1,
  coordinates: 2,
  matrix: 3,
  tint: 7,
  team: 8,
  number: 9,
  tangent: 10,
  bones: 11,
  weights: 12,
  moreCoordinates: 13,
};

/** The texture units the layers' textures and the models' frames are bound to. */
export const modelUnits = {
  diffuse: 0,
  relief: 1,
  orm: 2,
  looks: 3,
  normalMap: 4,
  emissive: 5,
  poses: 6,
  normals: 9,
} as const;

export const modelUniforms = [
  ...Object.keys(modelUnits),
  "viewProjection",
  "camera",
  "boneTexels",
  "frames",
  "rate",
  "sparse",
  "time",
  "geosetLook",
  "layerLook",
  "second",
  "cliff",
  "joined",
  "vertices",
  "size",
  "origin",
  "blend",
  "paint",
  "hd",
  "mapped",
  "glossy",
  "glowing",
  "baked",
  "rim",
  "rimTeam",
  "unshaded",
  "unfogged",
  "fades",
  "nearer",
  "picking",
  "strength",
  ...lightingUniforms,
];

export const modelVertex = `#version 300 es
precision highp float;
precision highp int;
precision highp sampler2D;
layout(location = ${attributes.position}) in vec3 position;
layout(location = ${attributes.normal}) in vec3 normal;
layout(location = ${attributes.coordinates}) in vec2 uv;
layout(location = ${attributes.matrix}) in vec4 m0;
layout(location = ${attributes.matrix + 1}) in vec4 m1;
layout(location = ${attributes.matrix + 2}) in vec4 m2;
layout(location = ${attributes.matrix + 3}) in vec4 m3;
layout(location = ${attributes.tint}) in vec3 tint;
layout(location = ${attributes.team}) in vec3 team;
layout(location = ${attributes.number}) in float number;
layout(location = ${attributes.tangent}) in vec4 tangent;
layout(location = ${attributes.bones}) in uvec4 bones;
layout(location = ${attributes.weights}) in vec4 weights;
layout(location = ${attributes.moreCoordinates}) in vec2 moreUv;
uniform mat4 viewProjection;
uniform mat3 camera; // toward the eye, right and up
uniform sampler2D poses;
uniform int boneTexels; // none for bones that keep still
uniform sampler2D looks;
uniform int frames;
uniform float rate;
uniform bool sparse;
uniform float time;
uniform int geosetLook;
uniform int layerLook;
uniform bool second;
uniform bool cliff;
uniform sampler2D relief;
uniform bool joined;
uniform sampler2D normals;
uniform int vertices;
uniform ivec2 size;
uniform vec2 origin;
uniform bool unshaded;
uniform bool unlit;
uniform bool pbr;
uniform float nearer;
uniform float strength;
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
${vertexLightGlsl}
${steepenedGlsl}
// The frame the copy is at, the next, and how far it is between them.
int now;
int next;
float share;
vec4 framed(sampler2D from, int x) {
  int last = textureSize(from, 0).y - 1;
  vec4 a = texelFetch(from, ivec2(x, min(now, last)), 0);
  return share > 0.0 ? mix(a, texelFetch(from, ivec2(x, min(next, last)), 0), share) : a;
}
mat4 bone(uint b) {
  int x = int(b) * boneTexels;
  return transpose(mat4(framed(poses, x), framed(poses, x + 1), framed(poses, x + 2), vec4(0.0, 0.0, 0.0, 1.0)));
}
// What turns a bone to the camera, one of nodes.ts's ways of facing it, as the copy's own axes have it.
mat3 toCamera(mat3 pose, int way) {
  mat3 to = transpose(mat3(normalize(m0.xyz), normalize(m1.xyz), normalize(m2.xyz))) * camera;
  if (way == ${facing.full}) return to;
  vec3 axis = normalize(way == ${facing.roundX} ? pose[0] : way == ${facing.roundY} ? pose[1] : pose[2]);
  vec3 front = way == ${facing.roundX} ? pose[1] : pose[0];
  vec3 ahead = normalize(front - dot(front, axis) * axis);
  vec3 wanted = to[0] - dot(to[0], axis) * axis;
  if (dot(wanted, wanted) < 1e-6) return mat3(1.0);
  wanted = normalize(wanted);
  return mat3(wanted, cross(axis, wanted), axis) * transpose(mat3(ahead, cross(axis, ahead), axis));
}
void main() {
  // Each copy starts at its own point of the loop, by its number (a cliff's is only its copy's).
  float at = time * rate + (cliff ? 0.0 : fract(number * 0.618034)) * float(frames);
  now = int(floor(at)) % frames;
  next = (now + 1) % frames;
  share = sparse ? fract(at) : 0.0;
  vec3 p = position;
  vec3 n = normal;
  vec3 t = tangent.xyz;
  if (boneTexels > 0) {
    mat4 s = mat4(0.0);
    float total = 0.0;
    for (int i = 0; i < 4; i++) {
      if (weights[i] > 0.0) {
        s += bone(bones[i]) * weights[i];
        total += weights[i];
      }
    }
    if (total > 0.0) {
      s /= total;
      p = (s * vec4(p, 1.0)).xyz;
      n = mat3(s) * n;
      t = mat3(s) * t;
      vec4 about = boneTexels > 3 ? framed(poses, int(bones[0]) * boneTexels + 3) : vec4(0.0);
      if (about.w > 0.5) {
        mat3 turn = toCamera(mat3(s), int(about.w + 0.5));
        p = about.xyz + turn * (p - about.xyz);
        n = turn * n;
        t = turn * t;
      }
    }
  }
  mat4 m = mat4(m0, m1, m2, m3);
  vec4 world = m * vec4(p, 1.0);
  if (cliff) {
    // Blended from its tile's four corners as the ground is, so the model's edges meet the ground beside it.
    vec2 u = clamp((world.xy - origin) / ${tileSize}.0, vec2(0.0), vec2(size - 1));
    ivec2 c = min(ivec2(floor(u)), max(size - 2, ivec2(0)));
    ivec2 d = min(c + 1, size - 1);
    vec2 f = u - vec2(c);
    float bottom = mix(texelFetch(relief, c, 0).r, texelFetch(relief, ivec2(d.x, c.y), 0).r, f.x);
    float top = mix(texelFetch(relief, ivec2(c.x, d.y), 0).r, texelFetch(relief, d, 0).r, f.x);
    world.z += mix(bottom, top, f.y);
  }
  vec4 own = framed(looks, geosetLook);
  vec4 look = framed(looks, layerLook);
  vec3 coordinates = vec3(second ? moreUv : uv, 1.0);
  vUv = vec2(dot(framed(looks, layerLook + 1).xyz, coordinates), dot(framed(looks, layerLook + 2).xyz, coordinates));
  vMoreUv = moreUv;
  vLook = vec3(own.a * look.x * strength, look.yz);
  vWorld = world.xyz;
  // A cliff's team is the corner of the block it takes its shade from (see cliffBatches); its cells start a bit before it.
  vShade = cliff ? vec3(clamp(world.xy, team.xy - 4.0, team.xy + ${blockTiles * tileSize - 4}.0), world.z) : vWorld;
  vNormal = mat3(m) * n;
  if (joined) {
    int texel = int(number) * vertices + gl_VertexID;
    vNormal = normalize(texelFetch(normals, ivec2(texel % ${normalsAcross}, texel / ${normalsAcross}), 0).xyz);
  }
  vColor = own.rgb * tint;
  if (!pbr && cliff) vColor = vertexLight(vNormal);
  else if (!pbr) vColor = unshaded || unlit ? clamp(vColor, 0.0, 1.0) : vertexLit(vColor, vNormal);
  if (pbr && cliff) vNormal = steepened(vNormal);
  vTangent = vec4(mat3(m) * t, tangent.w);
  vTeam = team;
  vNumber = number;
  gl_Position = viewProjection * world;
  if (nearer > 0.0) {
    float w = gl_Position.w;
    float by = min(w * w * nearer, ${nearerBy.most.toFixed(1)});
    gl_Position.z = (gl_Position.z - by) * w / max(w - by, 1.0);
  }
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
uniform int blend;
uniform int paint;
uniform bool hd;
uniform bool mapped;
uniform bool glossy;
uniform bool glowing;
uniform bool baked;
uniform vec3 rim;
uniform float rimTeam;
uniform bool unshaded;
uniform bool unfogged;
uniform bool fades;
uniform bool picking;
uniform bool cliff;
out vec4 color;
${litGlsl}
${blendFogGlsl}
${glaringGlsl}
// A linear colour drawn toward the team's, as far as \`much\` says, in hue as far as \`hue\` does.
vec3 toward(vec3 rgb, vec3 team, float hue, float much) {
  float bright = most(rgb);
  float glare = most(team);
  return mix(rgb / (bright + 0.001), team / (glare + 0.001), hue) * (bright + much * (min(bright, glare) - bright));
}
vec3 inFog(vec3 rgb, vec3 fogged) {
  return blendFogged(blend, rgb, fogged, unfogged ? 0.0 : fogHere(vWorld));
}
vec3 classic(vec4 texel) {
  vec3 rgb = texel.rgb * vColor;
  if (cliff) rgb = litTerrain(texel.rgb, vColor, vShade);
  return inFog(rgb, fogColor);
}
// HD's and Definitive Edition's, linear; \`edge\` is how strong the edges' colour is here.
vec3 inLight(vec4 texel, vec3 n, float edge) {
  vec3 team = linearOf(vTeam);
  vec3 rgb = texel.rgb;
  if (!hd) return thingOutside((unshaded ? rgb : litRough(rgb, n, vWorld)) * linearOf(vColor), vWorld);
  vec4 finish = glossy ? texture(orm, vUv) : vec4(1.0, 0.9, 0.0, 0.0);
  if (!cliff) rgb = toward(rgb, team, sqrt(finish.a), 0.95 * finish.a * finish.a);
  vec3 shaded = unshaded ? rgb : litBySky(rgb, finish.g, finish.b, n, vWorld);
  if (baked && !unlit) shaded *= texture(orm, vMoreUv).r;
  if (glowing && !unlit) {
    vec3 light = texture(emissive, vUv).rgb;
    shaded += mix(light, light * team, finish.a) * vLook.y;
  }
  if (cliff) return shifted(outside(shaded, vWorld));
  shaded *= linearOf(vColor);
  if (edge > 0.0) shaded = mix(shaded, toward(rim, team, rimTeam, rimTeam * rimTeam), edge);
  return shifted(thingOutside(shaded, vWorld));
}
void main() {
  if (vLook.x < 0.01) discard;
  vec4 texel = paint == ${paints.team} ? vec4(1.0) : texture(diffuse, vUv, cliff ? terrainBias() : 0.0);
  if (paint == ${paints.glow}) texel.rgb = vec3(most(texel.rgb));
  if (paint != ${paints.texture}) texel.rgb *= pbr ? linearOf(vTeam) : vTeam;
  if (blend == ${blends.key} && texel.a < 0.75) discard;
  float alpha = texel.a * vLook.x;
  if (picking) {
    if (blend > ${blends.key} && alpha < 0.5) discard;
    uint number = cliff ? 0u : uint(vNumber + 0.5); // a cliff cannot be picked
    color = vec4(float(number & 255u), float((number >> 8) & 255u), float((number >> 16) & 255u), 255.0) / 255.0;
    return;
  }
  vec3 shaded;
  if (pbr) {
    vec3 n = normalize(gl_FrontFacing ? vNormal : -vNormal);
    if (mapped) {
      vec3 t = normalize(vTangent.xyz - dot(vTangent.xyz, n) * n);
      vec3 b = cross(n, t) * vTangent.w;
      vec2 xy = texture(normalMap, vUv).rg * 2.0 - 1.0;
      n = normalize(t * xy.x + b * xy.y + n * sqrt(max(1.0 - dot(xy, xy), 0.0)));
    }
    if (facing) {
      color = vec4(n * 0.5 + 0.5, 1.0);
      return;
    }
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
  color = vec4(onCanvas(shaded), fades || blend > ${blends.key} ? alpha : 1.0);
}`;
