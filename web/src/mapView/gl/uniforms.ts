/** What a shader program is told before it draws: its uniforms, by their names, and the textures it reads. */

/** Where a program has its uniforms. One that none of its shaders reads is null there, and to set that does nothing. */
export type Uniforms<Name extends string> = Readonly<Record<Name, WebGLUniformLocation | null>>;

/** Those that a list of names has. */
export type UniformsIn<Names extends readonly string[]> = Uniforms<Names[number]>;

/** Finds the uniforms of a program. */
export function uniformsOf<const Name extends string>(
  gl: WebGL2RenderingContext,
  program: WebGLProgram,
  names: readonly Name[],
): Uniforms<Name> {
  const found = names.map((name) => [name, gl.getUniformLocation(program, name)]);
  return Object.fromEntries(found) as Uniforms<Name>;
}

/** Puts a texture in a texture unit, where a sampler set to the unit's number reads it. */
export function bindTexture(
  gl: WebGL2RenderingContext,
  unit: number,
  texture: WebGLTexture | null,
  kind: number = gl.TEXTURE_2D,
): void {
  gl.activeTexture(gl.TEXTURE0 + unit);
  gl.bindTexture(kind, texture);
}
