import { describe, expect, it, vi } from "vitest";
import { forgetPrograms, program, shaders, startPrograms } from "./program.ts";

/** A context that keeps the programs made and the sources they were made of, which link unless `broken`. */
function context(linear = false, broken = false) {
  const sources: string[] = [];
  let made = 0;
  const gl = {
    VERTEX_SHADER: 1,
    FRAGMENT_SHADER: 2,
    LINK_STATUS: 3,
    drawingBufferFormat: linear ? 2 : 1,
    SRGB8_ALPHA8: 2,
    createProgram: () => ({ number: ++made }),
    createShader: (type: number) => ({ type }),
    shaderSource: (_: unknown, source: string) => sources.push(source),
    compileShader: () => {},
    attachShader: () => {},
    linkProgram: () => {},
    deleteShader: vi.fn(),
    getProgramParameter: vi.fn(() => !broken),
    getShaderInfoLog: ({ type }: { type: number }) => (type === 2 ? "No such name." : ""),
    getProgramInfoLog: () => "It does not link.",
    getExtension: () => null,
  };
  return { gl: gl as unknown as WebGL2RenderingContext, sources, calls: gl, count: () => made };
}

const one = shaders(
  "#version 300 es\nvoid main() {}",
  "#version 300 es\nvoid main() { /* one */ }",
);
const two = shaders(
  "#version 300 es\nvoid main() {}",
  "#version 300 es\nvoid main() { /* two */ }",
);

/** The modules of every pass, which name their shaders as they load. */
const passes = import.meta.glob(["./*.ts", "!./*.test.ts"], { eager: true });

describe("the shader programs", () => {
  it("declare every attribute before they use the number of a copy or a draw", () => {
    expect(Object.keys(passes)).toContain("./castPass.ts");
    const { gl, sources } = context();
    startPrograms(gl, false);
    const numbers = /\bgl_InstanceID\b|(?<!int )\bdrawn \*/;
    const numbered = sources.filter((source) => numbers.test(source));
    expect(numbered.length).toBeGreaterThanOrEqual(4);
    for (const source of numbered) {
      const after = source.slice(source.search(numbers));
      expect(after.match(/^layout\(location = \d+\) in .*$/gm)).toBeNull();
    }
  });

  it("are made once for a context, and waited for once each", () => {
    const { gl, calls, count } = context();
    const made = program(gl, one);
    expect(program(gl, one)).toBe(made);
    expect(program(gl, two)).not.toBe(made);
    expect([count(), calls.getProgramParameter.mock.calls.length]).toEqual([2, 2]);
    // What they were compiled from is not needed any more.
    expect(calls.deleteShader).toHaveBeenCalledTimes(4);
    expect(program(context().gl, one)).not.toBe(made);
  });

  it("can all be started ahead, with no wait for any", () => {
    const { gl, calls, count } = context();
    startPrograms(gl, false);
    const started = count();
    expect(started).toBeGreaterThanOrEqual(2);
    expect(calls.getProgramParameter).not.toHaveBeenCalled();
    program(gl, one);
    startPrograms(gl, false);
    expect(count()).toBe(started);
  });

  it("are others where the context blends in linear light", () => {
    const { gl, sources } = context();
    startPrograms(gl, true);
    expect(sources.every((source) => source.includes("#define LIGHT"))).toBe(true);
    sources.length = 0;
    startPrograms(gl, false);
    expect(sources.length).toBeGreaterThanOrEqual(4);
    expect(sources.some((source) => source.includes("#define LIGHT"))).toBe(false);
  });

  it("are made anew after the context was lost", () => {
    const { gl, count } = context();
    program(gl, one);
    forgetPrograms(gl);
    program(gl, one);
    expect(count()).toBe(2);
  });

  it("say what the compiler says of one that is broken", () => {
    expect(() => program(context(false, true).gl, one)).toThrow("No such name.\nIt does not link.");
  });
});
