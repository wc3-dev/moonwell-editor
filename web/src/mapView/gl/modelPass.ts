/**
 * Draws the geosets of models by the shader of modelShader.ts: each layer of one over the last, by what its file says of how
 * it blends, from which side it shows and whether it minds what is before it.
 */
import { blends, type LayerTexture, teamColorId, teamGlowId } from "../model/layers.ts";
import { type MapGeoset, type MapLayer, pageAt } from "../model/model.ts";
import { blendAs, covers } from "./blending.ts";
import { type Lighting, setLighting } from "./lighting.ts";
import { modelFragment, modelUniforms, modelVertex } from "./modelShader.ts";
import type { StoredModel } from "./modelStore.ts";
import {
  is,
  modelUnits,
  type PosedFrame,
  type Standing,
  setPosedFrame,
  setPosedModel,
} from "./posed.ts";
import { program, shaders } from "./program.ts";
import type { SeamlessNormals } from "./seams.ts";
import { bindTexture, type UniformsIn, uniformsOf } from "./uniforms.ts";
import type { GeosetPlace } from "./vertices.ts";
import { lineIndices } from "./wire.ts";

/** A layer on the card: its textures, null for a map it does not have. */
export type DrawnLayer = {
  layer: MapLayer;
  /** Its texture, and those it shows in turn. */
  texture: WebGLTexture;
  pages: Map<LayerTexture, WebGLTexture> | null;
  orm: WebGLTexture | null;
  normalMap: WebGLTexture | null;
  emissive: WebGLTexture | null;
  /** What it is, in the bits the shader reads (posed.ts). */
  bits: number;
};

/** A geoset of a batch on the card: its vertices, and its layers. */
export type Drawn = {
  place: GeosetPlace;
  geoset: MapGeoset;
  layers: DrawnLayer[];
  /** Its layer that says where it is, for picking: of those that show anything one that covers or mixes with what is behind it, if it has any. */
  body: DrawnLayer | undefined;
  /** What cliffNormals.ts reads of it. */
  positions: Float32Array;
  normals: Float32Array;
  /** A cliff's normals; null until every cliff's model has loaded. */
  joined: SeamlessNormals | null;
};

/** What geosets are drawn with in a frame. */
export type ModelFrame = PosedFrame & {
  light: Lighting;
  /** Whether to draw them in the colours of their things' numbers. */
  picking: boolean;
  /** Is told before each layer whether it is one whose ways of facing count beside its colours (target.ts). */
  faces: (on: boolean) => void;
};

/** The texture a layer shows, `time` seconds after the clock began. */
export function textureAt(each: DrawnLayer, stored: StoredModel, time: number): WebGLTexture {
  const { layer, pages, texture } = each;
  return pages?.get(pageAt(layer, stored.model.loop, time * 1000)) ?? texture;
}

/** What a layer is, by its file and the maps it has, in the bits the shader reads; `pbr` in HD and Definitive Edition. */
export function bitsOf(
  layer: MapLayer,
  { orm, normalMap, emissive }: Pick<DrawnLayer, "orm" | "normalMap" | "emissive">,
  pbr: boolean,
): number {
  const { hd, texture } = layer;
  const team = { [teamColorId]: is.team, [teamGlowId]: is.glow }[texture.name] ?? 0;
  // Classic draws every layer by the first coordinates, whatever its file says (seen in 3.0.1, on the caves' walls and floors).
  const own =
    team |
    (pbr && layer.coordinates ? is.second : 0) |
    (layer.unshaded ? is.unshaded : 0) |
    (layer.unfogged ? is.unfogged : 0) |
    (normalMap ? is.mapped : 0);
  if (!hd) return own;
  const maps =
    (orm ? is.glossy : 0) | (emissive ? is.glowing : 0) | (hd.baked && orm ? is.baked : 0);
  return own | is.hd | maps;
}

const sources = shaders(modelVertex, modelFragment);

export class ModelPass {
  private readonly program: WebGLProgram;
  private readonly uniforms: UniformsIn<typeof modelUniforms>;
  /** The edges of each geoset's triangles, by its place, made when wireframe is first drawn. */
  private readonly wires = new Map<GeosetPlace, { buffer: WebGLBuffer; count: number }>();
  private frame: ModelFrame | null = null;
  private standing: Standing | null = null;

  constructor(private readonly gl: WebGL2RenderingContext) {
    this.program = program(gl, sources);
    this.uniforms = uniformsOf(gl, this.program, modelUniforms);
  }

  /** Makes ready to draw geosets in a frame. */
  begin(frame: ModelFrame): void {
    const { gl, uniforms } = this;
    this.frame = frame;
    gl.useProgram(this.program);
    setPosedFrame(gl, uniforms, frame);
    setLighting(gl, uniforms, frame.light);
    gl.uniform1i(uniforms.picking, frame.picking ? 1 : 0);
    for (const name of ["diffuse", "orm", "normalMap", "emissive", "normals"] as const) {
      gl.uniform1i(uniforms[name], modelUnits[name]);
    }
  }

  /** Has the geosets after be drawn for these copies of their model. */
  use(standing: Standing): void {
    this.standing = standing;
    this.gl.useProgram(this.program);
    setPosedModel(this.gl, this.uniforms, standing, this.frame?.time ?? 0);
  }

  /** Draws these layers of a geoset, the first of them whole if `solid`. */
  draw(drawn: Drawn, layers: readonly (DrawnLayer | undefined)[], solid: boolean): void {
    const { gl, uniforms, frame, standing } = this;
    if (!frame || !standing) return;
    const { stored, cliff, room } = standing;
    const { geoset, place, joined } = drawn;
    gl.bindVertexArray(place.page.vao);
    if (joined) {
      this.bind(modelUnits.normals, joined.texture);
      gl.uniform2i(uniforms.vertices, geoset.positions.length / 3, place.first);
    }
    const own = (geoset.solid ? 0 : is.faded) | (joined ? is.joined : 0);
    layers.forEach((each, index) => {
      if (!each) return;
      const { layer } = each;
      const first = solid && index === 0;
      frame.faces(first);
      this.bind(modelUnits.diffuse, textureAt(each, stored, frame.time));
      this.useLayer(each, geoset.look, own);
      // One seen from both sides is drawn whole; cliffs are, whatever their files say.
      if (layer.twoSided || cliff) gl.disable(gl.CULL_FACE);
      else gl.enable(gl.CULL_FACE);
      if (first) blendAs(gl, blends.none);
      else blendAs(gl, covers(layer.blend) ? blends.blend : layer.blend);
      if (layer.overAll) gl.depthFunc(gl.ALWAYS);
      // Of what blends only a solid material that is see-through hides what comes after it (seen in 3.0.1 on wings and ghosts). To be
      // picked each does: all are drawn at once then, in any order.
      const hides = (solid || covers(layer.blend)) && !layer.noDepth;
      gl.depthMask(frame.picking || hides);
      if (frame.light.wireframe) this.drawWire(drawn, room.count);
      else {
        const { length } = geoset.indices;
        gl.drawElementsInstanced(gl.TRIANGLES, length, gl.UNSIGNED_INT, place.start, room.count);
      }
      if (layer.overAll) gl.depthFunc(gl.LEQUAL);
    });
  }

  private bind(unit: number, texture: WebGLTexture | null): void {
    if (texture) bindTexture(this.gl, unit, texture);
  }

  // Sets what a layer is, `own` its geoset's bits beside its own, and binds its maps.
  private useLayer(each: DrawnLayer, geosetLook: number, own: number): void {
    const { gl, uniforms } = this;
    const { layer, orm, normalMap, emissive, bits } = each;
    gl.uniform4i(uniforms.part, geosetLook, layer.look, layer.blend, bits | own);
    if (!layer.hd) return;
    const { color, team } = layer.hd.rim ?? { color: [0, 0, 0], team: 0 };
    gl.uniform4f(uniforms.rim, color[0] ?? 0, color[1] ?? 0, color[2] ?? 0, team);
    this.bind(modelUnits.orm, orm);
    this.bind(modelUnits.normalMap, normalMap);
    this.bind(modelUnits.emissive, emissive);
  }

  // A geoset's triangles as lines; its page's vertex array, which is bound, gets its triangles back.
  private drawWire({ place, geoset }: Drawn, copies: number): void {
    const { gl } = this;
    let wire = this.wires.get(place);
    if (!wire) {
      const lines = Uint32Array.from(lineIndices(geoset.indices), (corner) => place.first + corner);
      wire = { buffer: gl.createBuffer(), count: lines.length };
      gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, wire.buffer);
      gl.bufferData(gl.ELEMENT_ARRAY_BUFFER, lines, gl.STATIC_DRAW);
      this.wires.set(place, wire);
    }
    gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, wire.buffer);
    gl.drawElementsInstanced(gl.LINES, wire.count, gl.UNSIGNED_INT, 0, copies);
    gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, place.page.triangles);
  }

  dispose(): void {
    for (const { buffer } of this.wires.values()) this.gl.deleteBuffer(buffer);
  }
}
