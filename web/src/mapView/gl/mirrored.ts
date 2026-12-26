/**
 * How much of the sky a surface mirrors to the eye, by how squarely it is seen and how rough it is: two shares, one of
 * its own mirrored colour and one of white, which only counts at a slant. HD and Definitive Edition read them from a
 * table (3.0.1), which is not in the game's files; this one follows from the way their shaders mirror the sun (GGX, with
 * Schlick's edges). The usual short formula for it (Karis) gives smooth ground a grey sheen from above the game's has not.
 */

/** How many steps each way the table has. */
const side = 32;

/** The first `count` numbers from 0 to 1 whose halves, quarters and so on are filled evenly (Van der Corput). */
function evenly(count: number): number[] {
  return Array.from({ length: count }, (_, index) => {
    let [value, half] = [0, 0.5];
    for (let left = index; left > 0; left >>= 1, half /= 2) if (left & 1) value += half;
    return value;
  });
}

/** The two shares of a surface whose normal is `across` (a cosine) from the eye, `rough` from 0 to 1. */
export function mirroredShares(across: number, rough: number, looks = 512): [number, number] {
  const a = rough * rough;
  const k = a / 2;
  const aside = Math.sqrt(1 - across * across);
  const passes = (cosine: number) => cosine / (cosine * (1 - k) + k);
  let [own, white] = [0, 0];
  for (const [index, share] of evenly(looks).entries()) {
    // A small facet turned as such a surface's are, and the light it throws to the eye.
    const facet = Math.sqrt((1 - share) / (1 + (a * a - 1) * share));
    const turn = (2 * Math.PI * (index + 0.5)) / looks;
    const seen = Math.sqrt(1 - facet * facet) * Math.cos(turn) * aside + facet * across;
    const light = 2 * seen * facet - across;
    if (light <= 0) continue;
    const shown = (passes(across) * passes(light) * seen) / (facet * across);
    const edge = (1 - seen) ** 5;
    own += (1 - edge) * shown;
    white += edge * shown;
  }
  return [own / looks, white / looks];
}

/** The table's shares, which take a while to work out: they are kept once they are known. */
let shares: Float32Array | null = null;

function tableOfShares(): Float32Array {
  const table = new Float32Array(side * side * 2);
  for (let row = 0; row < side; row++)
    for (let column = 0; column < side; column++)
      table.set(
        mirroredShares((column + 0.5) / side, (row + 0.5) / side),
        (row * side + column) * 2,
      );
  return table;
}

/** The table as a texture: across it how squarely the surface is seen, up it how rough it is, both 0 to 1. */
export function mirroredTable(gl: WebGL2RenderingContext): WebGLTexture {
  shares ??= tableOfShares();
  const texture = gl.createTexture();
  gl.bindTexture(gl.TEXTURE_2D, texture);
  gl.pixelStorei(gl.UNPACK_ALIGNMENT, 1);
  gl.texImage2D(gl.TEXTURE_2D, 0, gl.RG16F, side, side, 0, gl.RG, gl.FLOAT, shares);
  for (const filter of [gl.TEXTURE_MIN_FILTER, gl.TEXTURE_MAG_FILTER])
    gl.texParameteri(gl.TEXTURE_2D, filter, gl.LINEAR);
  for (const wrap of [gl.TEXTURE_WRAP_S, gl.TEXTURE_WRAP_T])
    gl.texParameteri(gl.TEXTURE_2D, wrap, gl.CLAMP_TO_EDGE);
  return texture;
}
