/** What the tests of what goes to the graphics card stand on. */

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
