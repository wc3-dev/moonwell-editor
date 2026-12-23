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
