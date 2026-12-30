/** Wireframe: WebGL2 cannot draw triangles as their edges, so the edges are drawn as lines of their own. */

/** The edges of `triangles` (three vertices each) as lines (two vertices each), each edge once. */
export function lineIndices(triangles: ArrayLike<number>): Uint16Array {
  const seen = new Set<number>();
  const lines: number[] = [];
  for (let at = 0; at + 2 < triangles.length; at += 3) {
    for (let side = 0; side < 3; side++) {
      const a = triangles[at + side] ?? 0;
      const b = triangles[at + ((side + 1) % 3)] ?? 0;
      const edge = Math.min(a, b) * 65536 + Math.max(a, b);
      if (seen.has(edge)) continue;
      seen.add(edge);
      lines.push(a, b);
    }
  }
  return Uint16Array.from(lines);
}
