import type { PlacedThing, ThingTable } from "@wc3-dev/moonwell-editor-bridge";

/** The placed things of a table, each by itself. */
export function thingsOf(table: ThingTable): PlacedThing[] {
  const { looks, look, number, ref } = table;
  const { x, y, z, facing, scaleX, scaleY, scaleZ, roll, pitch, circle, scale, fileFacing } = table;
  const at = (column: number[], i: number) => column[i] as number;
  return number.map((own, i) => ({
    ...(looks[at(look, i)] as ThingTable["looks"][number]),
    number: own,
    ref: ref[i] || null,
    x: at(x, i),
    y: at(y, i),
    z: at(z, i),
    facing: at(facing, i),
    scaleX: at(scaleX, i),
    scaleY: at(scaleY, i),
    scaleZ: at(scaleZ, i),
    roll: at(roll, i),
    pitch: at(pitch, i),
    circle: at(circle, i),
    scale: at(scale, i),
    fileFacing: fileFacing[i] === facing[i] ? null : at(fileFacing, i),
  }));
}

/** The same of a table as the file that comes with a scene has it. */
export function readThings(file: ArrayBuffer | Uint8Array): PlacedThing[] {
  return thingsOf(JSON.parse(new TextDecoder().decode(file)));
}
