/** What the tests of what goes to the graphics card stand on. */
import { mat3, mat4 } from "gl-matrix";
import type { Lighting } from "./lighting.ts";

/** What a list's texture holds, and how many rows each write had. */
export type FakeTexture = { numbers: Uint32Array; writes: number[] };

/** The few calls a list needs, on textures that can be looked into. */
export function fakeGl(): WebGL2RenderingContext {
  let bound: FakeTexture | null = null;
  const gl = {
    createTexture: (): FakeTexture => ({ numbers: new Uint32Array(), writes: [] }),
    deleteTexture: () => {},
    activeTexture: () => {},
    texParameteri: () => {},
    pixelStorei: () => {},
    bindTexture: (_: number, texture: FakeTexture | null) => {
      bound = texture;
    },
    texStorage2D: (_: number, _levels: number, _format: number, width: number, height: number) => {
      if (bound) bound.numbers = new Uint32Array(width * height);
    },
    texSubImage2D: (...[, , , row, width, height, , , numbers, from]: number[]) => {
      const list = numbers as unknown as Uint32Array;
      const [start = 0, across = 0, rows = 0] = [from, width, height];
      bound?.numbers.set(list.subarray(start, start + across * rows), (row ?? 0) * across);
      bound?.writes.push(rows);
    },
  };
  return gl as unknown as WebGL2RenderingContext;
}

/** A texture of floats: the numbers it was made of, which are changed in place, and which rows were written since. */
export type FakeFloats = {
  width: number;
  height: number;
  texels: Float32Array;
  written: { from: number; to: number }[];
};

/** For `vi.mock("./program.ts")`: the textures of floats without a graphics card. */
export const floatTextures = {
  fullScreen: "",
  shaders: () => [],
  floatTexture: (_: unknown, width: number, height: number, texels: Float32Array): FakeFloats => ({
    width,
    height,
    texels,
    written: [],
  }),
  floatRows: (
    _: unknown,
    { written }: FakeFloats,
    _width: number,
    rows: FakeFloats["written"][0],
  ) => written.push(rows),
};

/** A context that makes an object for every create call, and keeps which textures were bound and deleted. */
export function anyGl(): { gl: WebGL2RenderingContext; bound: unknown[]; deleted: unknown[] } {
  const bound: unknown[] = [];
  const deleted: unknown[] = [];
  const gl = new Proxy(
    {},
    {
      get: (_, name: string) => {
        if (name === "bindTexture")
          return (_target: unknown, texture: unknown) => bound.push(texture);
        if (name === "deleteTexture") return (texture: unknown) => texture && deleted.push(texture);
        if (name.startsWith("create")) return () => ({});
        return () => null;
      },
    },
  ) as WebGL2RenderingContext;
  return { gl, bound, deleted };
}

/** A context that keeps what it is told, with a uniform's name in the place of where it is. */
export function listening() {
  const told: [string, ...unknown[]][] = [];
  const gl = new Proxy({} as Record<string, unknown>, {
    get: (_, name: string) => {
      if (name === "getUniformLocation") return (_program: unknown, uniform: string) => uniform;
      if (name.startsWith("create")) return () => ({});
      if (/^[A-Z0-9_]+$/.test(name)) return name;
      return (...values: unknown[]) => void told.push([name, ...values]);
    },
  });
  return { gl: gl as unknown as WebGL2RenderingContext, told };
}

/** Light from straight above, without shadows or fog. */
export const plainLight = {
  ...{ toward: [0, 0, 1], color: [1, 1, 1], ambient: [0, 0, 0], sky: null, eye: [0, 0, 0] },
  ...{ shadow: { texture: {}, matrix: mat4.create(), on: false }, fog: null, overlay: null },
  ...{ dark: null, unlit: true, wireframe: false, skyTurn: mat3.create() },
} as unknown as Lighting;

/** What a shader has besides its own functions, for `glslFunction`: numbers only. */
const builtIn = {
  ...{ abs: Math.abs, floor: Math.floor, max: Math.max, min: Math.min, sign: Math.sign },
  fract: (x: number) => x - Math.floor(x),
  mod: (x: number, y: number) => x - y * Math.floor(x / y),
  float: Number,
  int: Math.trunc,
};

/**
 * A function of a shader as one of the page's, to be tried without a graphics card. It and those it calls, which `others` names, may
 * take, make and give numbers alone: no vectors.
 */
export function glslFunction(
  source: string,
  name: string,
  others: readonly string[] = [],
): (...values: (number | boolean)[]) => number | boolean {
  const kinds = "(?:float|int|bool)";
  const written = (each: string): string => {
    const found = new RegExp(`\\n${kinds} ${each}\\(([^)]*)\\) \\{\\n(.*?)\\n\\}`, "s").exec(
      source,
    );
    if (!found) throw new Error(`The shader has no function ${each}.`);
    const [, parameters = "", body = ""] = found;
    const bare = (text: string, by: string) =>
      text.replaceAll(new RegExp(`\\b${kinds} (?=\\w)`, "g"), by);
    return `function ${each}(${bare(parameters, "")}) {${bare(body, "let ")}}`;
  };
  const all = [...others, name].map(written).join("\n");
  return new Function(...Object.keys(builtIn), `${all}\nreturn ${name};`)(
    ...Object.values(builtIn),
  );
}
