/** What a layer of models draws of a model for a batch: its geosets and its emitters, with the textures of each loaded. */

import type { MapEmitter } from "../model/emitters.ts";
import { mapPaths, texturePaths } from "../model/files.ts";
import { blends, type LayerTexture, teamColorId, teamGlowId } from "../model/layers.ts";
import { type MapGeoset, type MapLayer, turnsPages } from "../model/model.ts";
import type { Batch } from "./batches.ts";
import { modelReach } from "./culling.ts";
import type { ModelKit } from "./modelKit.ts";
import { bitsOf, type Drawn, type DrawnLayer } from "./modelPass.ts";
import type { StoredModel } from "./modelStore.ts";
import type { DrawnEmitter } from "./particles.ts";
import type { Turn } from "./turns.ts";

/** The picture of the glow in the team's colour, player 1's; every player's has its shape. */
const glowPath = "ReplaceableTextures\\TeamGlow\\TeamGlow00.blp";

export type Dressed = { geosets: Drawn[]; emitters: DrawnEmitter[] };

/** A geoset or an emitter that blends, by what says when its turn comes. */
export type Blending = Turn & { drawn: Drawn | DrawnEmitter };

/** Loads the textures of a model that is on the card, as a batch has them. */
export async function dressed(kit: ModelKit, stored: StoredModel, batch: Batch): Promise<Dressed> {
  const { geosets, emitters } = stored.model;
  const [layers, pictures] = await Promise.all([
    Promise.all(geosets.map((geoset) => layersOf(kit, geoset, batch))),
    Promise.all(emitters.map(({ texture }) => image(kit, texture, batch, false))),
  ]);
  return {
    geosets: geosets.flatMap((geoset, index) =>
      geosetOf(kit, stored, geoset, index, layers[index]),
    ),
    emitters: emitters.flatMap((emitter, index) =>
      emitterOf(stored, emitter, index, pictures[index]),
    ),
  };
}

/** What blends of it, in no order. */
export function blendingOf({ geosets, emitters }: Dressed): Blending[] {
  const turnOf = ({ priority, middle }: Turn, last: boolean): Turn => ({ priority, middle, last });
  return [
    ...geosets
      .filter(({ geoset }) => !geoset.solid)
      .map((drawn) => ({ ...turnOf(drawn.geoset, false), drawn })),
    // An effect that shines over its thing does so over all of it.
    ...emitters.map((drawn) => {
      return { ...turnOf(drawn.emitter, (drawn.emitter.effect?.over ?? 0) > 0), drawn };
    }),
  ];
}

/** What of it says where it is, for picking: the geosets that show, or its particles where none does. */
export function pickedOf({ geosets, emitters }: Dressed): readonly (Drawn | DrawnEmitter)[] {
  const seen = geosets.filter(({ body }) => body);
  return seen.length > 0 ? seen : emitters;
}

/** Whether what is drawn of a model is another from moment to moment: it moves, gives off particles, or has textures that follow one another. */
export function isMoving({ animation, loop }: StoredModel["model"], drawn: Dressed): boolean {
  const layers = drawn.geosets.flatMap((geoset) => geoset.layers);
  return (
    animation.frames > 1 ||
    drawn.emitters.length > 0 ||
    layers.some(({ layer }) => turnsPages(layer, loop))
  );
}

/** How far a model reaches from its place, and its particles. */
export type Reach = { model: number; particles: number };

export function reachOf({ geosets, emitters, animation }: StoredModel["model"]): Reach {
  const positions = geosets.map((geoset) => geoset.positions);
  return {
    model: modelReach(positions, animation),
    particles: Math.max(0, ...emitters.map(({ reach }) => reach)),
  };
}

function geosetOf(
  { store }: ModelKit,
  stored: StoredModel,
  geoset: MapGeoset,
  index: number,
  layers: DrawnLayer[] = [],
): Drawn[] {
  const buffers = stored.buffers[index];
  if (!buffers) return [];
  const { positions, normals } = geoset;
  // One that does not blend a texture that is clear all over.
  const shows = ({ layer, texture, pages }: DrawnLayer) =>
    !layer.blend || [texture, ...(pages?.values() ?? [])].some((each) => !store.isClear(each));
  const seen = layers.filter(shows);
  const body = seen.find(({ layer }) => layer.blend <= blends.blend) ?? seen[0];
  return [{ ...buffers, geoset, layers, body, positions, normals, joined: null }];
}

function emitterOf(
  stored: StoredModel,
  emitter: MapEmitter,
  index: number,
  picture: WebGLTexture | undefined,
): DrawnEmitter[] {
  const buffers = stored.emitters[index];
  return buffers && picture ? [{ ...buffers, emitter, index, picture }] : [];
}

function layersOf(
  kit: ModelKit,
  { layers, tangents }: MapGeoset,
  batch: Batch,
): Promise<DrawnLayer[]> {
  return Promise.all(layers.map((layer) => layerOf(kit, layer, batch, tangents !== null)));
}

async function layerOf(
  kit: ModelKit,
  layer: MapLayer,
  batch: Batch,
  tangents: boolean,
): Promise<DrawnLayer> {
  const { store, pbr } = kit;
  const { hd } = layer;
  const own = (texture: LayerTexture) => image(kit, texture, batch, hd !== null);
  const map = (texture: LayerTexture | null | undefined, paths: string[], srgb = false) =>
    store.texture(paths, texture ?? layer.texture, srgb);
  const glowing = typeof hd?.emissive?.name === "string" ? [hd.emissive.name] : [];
  const [texture, orm, normalMap, emissive, ...pages] = await Promise.all([
    own(layer.texture),
    map(hd?.orm, mapPaths(layer, batch, "orm")),
    // The normal map counts only with the tangents to turn it by.
    map(hd?.normal, tangents ? mapPaths(layer, batch, "normal") : []),
    map(hd?.emissive, glowing, pbr),
    ...[...(layer.pages?.values() ?? [])].map(
      async (page): Promise<[LayerTexture, WebGLTexture]> => [page, await own(page)],
    ),
  ]);
  const maps = { orm, normalMap, emissive };
  const shows = layer.pages ? new Map(pages) : null;
  return { layer, texture, pages: shows, ...maps, bits: bitsOf(layer, maps, pbr) };
}

// The picture a layer or an emitter names, or what stands in for it.
async function image(
  { store, missing, pbr }: ModelKit,
  texture: LayerTexture,
  batch: Batch,
  hd: boolean,
): Promise<WebGLTexture> {
  if (texture.name === teamColorId) return missing;
  const paths = texture.name === teamGlowId ? [glowPath] : texturePaths(texture.name, batch, hd);
  return (await store.texture(paths, texture, pbr)) ?? missing;
}
