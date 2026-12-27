/** What changes the look of a model's parts while an animation plays, and where each part's look is among the model's. */
import type { ModelLayer } from "./layers.ts";
import type { ParsedModel } from "./mdx.ts";
import { isTrack, type Moment, mostOf, numberAt, valueAt, vectorAt } from "./tracks.ts";

/** What gives a part its look at a moment, some texels of four numbers, and what its file has it go by. */
export type Look = { values?: unknown[]; at(moment: Moment): readonly number[] };

/** The looks of a model's parts, one after the other. */
export class Looks {
  /** How many texels they take. */
  texels = 0;
  readonly #placed: { at: number; look: Look }[] = [];

  /** Keeps room for a look of so many texels. Gives where it is. */
  place(look: Look, size: number): number {
    const at = this.texels;
    this.#placed.push({ at, look });
    this.texels += size;
    return at;
  }

  /** What the file has them go by. */
  get values(): unknown[] {
    return this.#placed.flatMap(({ look }) => look.values);
  }

  /** Writes how all of them are at a moment. */
  write(moment: Moment, into: Float32Array): void {
    for (const { at, look } of this.#placed) into.set(look.at(moment), at * 4);
  }
}

/** The bit of a geoset animation's flags that says it has a colour. */
export const hasColor = 2;

/** What gives a geoset its colour and alpha at a moment: red, green, blue and alpha. */
export function lookOfGeoset(model: ParsedModel, index: number) {
  const own = model.GeosetAnims.filter((each) => each.GeosetId === index);
  return {
    values: own.flatMap(({ Alpha, Color, Flags }) => (Flags & hasColor ? [Alpha, Color] : [Alpha])),
    /** At most how much of it is seen while the sequence plays that a moment is in. */
    most: (moment: Moment): number =>
      own.reduce((most, { Alpha }) => most * mostOf(Alpha, moment, 1), 1),
    at(moment: Moment): [number, number, number, number] {
      const look: [number, number, number, number] = [1, 1, 1, 1];
      for (const { Alpha, Color, Flags } of own) {
        look[3] *= numberAt(Alpha, moment, 1);
        if ((Flags & hasColor) === 0) continue;
        const color = vectorAt(Color, moment, [1, 1, 1]);
        // A plain one has its red first, the keys of one that changes their blue (both seen in 3.0.1).
        if (isTrack(Color)) color.reverse();
        for (let part = 0; part < 3; part++) look[part] = (look[part] ?? 1) * (color[part] ?? 1);
      }
      return look;
    },
  };
}

/** Texels a layer's look takes. */
export const layerTexels = 3;

/**
 * What gives a layer its look at a moment: its alpha, how much light its emissive map gives and how strong its edges' colour is;
 * then two rows that move its texture's coordinates, moved, then turned and scaled about the texture's middle.
 */
export function lookOfLayer(model: ParsedModel, { source }: ModelLayer) {
  const movement = model.TextureAnims?.[source.TVertexAnimId ?? -1];
  const { Translation, Rotation, Scaling } = movement ?? {};
  const { Alpha, EmissiveGain, FresnelOpacity } = source;
  return {
    values: [Alpha, EmissiveGain, FresnelOpacity, Translation, Rotation, Scaling],
    at(moment: Moment): number[] {
      const look = [
        numberAt(Alpha, moment, 1),
        numberAt(EmissiveGain, moment, 1),
        numberAt(FresnelOpacity, moment, 0),
        0,
      ];
      const [x = 0, y = 0] = valueAt(Translation, moment) ?? [];
      const [, , z = 0, w = 1] = valueAt(Rotation, moment) ?? [];
      const [across = 1, down = 1] = valueAt(Scaling, moment) ?? [];
      const [cos, sin] = [w * w - z * z, 2 * w * z];
      const row = (a: number, b: number) => [a, b, 0.5 + a * (x - 0.5) + b * (y - 0.5), 0];
      return [...look, ...row(across * cos, -across * sin), ...row(down * sin, down * cos)];
    },
  };
}
