import { expect, it } from "vitest";
import { connect, part, readThings, thingsOf } from "./index.ts";
import { lookAtAMap, tableOf } from "./testing.ts";

it("gives each thing of a table all that it is", async () => {
  connect(lookAtAMap());
  await part("map").open({ path: "C:\\Maps\\Sample", discard: false });
  const [one] = thingsOf(await part("terrain").things({ mode: "de" }));
  if (!one) throw new Error("The map has nothing on it.");
  const things = [
    { ...one, number: 1, x: 5, y: -6, z: 7, facing: 2, circle: 40, fileFacing: null },
    { ...one, number: 2, ref: null, scaleX: 1, scaleY: 2, scaleZ: 3, scale: 4 },
    { ...one, number: 9, ref: "gg_dest", facing: 1, fileFacing: 3, roll: 0.5, pitch: 0.25 },
  ];
  expect(thingsOf(tableOf(things))).toEqual(things);
});

it("reads a table's file as the core writes it, where many things have one look", async () => {
  const core = lookAtAMap();
  connect(core);
  await part("map").open({ path: "C:\\Maps\\Sample", discard: false });
  const { ground } = await part("terrain").scene({ mode: "de" });
  const table = await part("terrain").things({ mode: "de" });

  const read = await core.read(`/terrain/things?number=${ground}`, (bytes) => readThings(bytes));

  expect(read).toEqual(thingsOf(table));
  expect(table.looks.length).toBeLessThan(table.number.length);
  const footmen = read?.filter(({ typeId }) => typeId === "hfoo");
  expect(footmen?.length).toBeGreaterThan(1);
  expect(footmen?.every(({ kind, fileFacing }) => kind === "unit" && fileFacing === null)).toBe(
    true,
  );
});
