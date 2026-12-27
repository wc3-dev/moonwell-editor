import { expect, it, vi } from "vitest";
import type { MapModel } from "../model/model.ts";
import { footman } from "../testing.ts";
import { acrossOf } from "./circles.ts";
import { ClassicReaches } from "./classicReach.ts";

/** A model that reaches so far, as Classic has it. */
const reaching = (x: number) =>
  ({
    geosets: [
      {
        positions: new Float32Array([x, 0, 50]),
        weights: new Uint8Array(4),
        layers: [{ blend: 0, texture: { name: "a.blp" } }],
      },
    ],
    animation: { bones: 0, boneTexels: 3, poses: new Float32Array() },
  }) as unknown as MapModel;

it("knows how far Classic's models reach once they have loaded, each asked for once and all told of together", async () => {
  const load = vi.fn(async (path: string) => (path === "New.mdx" ? null : reaching(150)));
  const arrived = vi.fn();
  const reaches = new ClassicReaches(load, arrived);
  const [tree, dead, fresh] = [
    footman({ model: "Tree.mdx" }),
    footman({ model: "Tree.mdx", dead: true }),
    footman({ model: "New.mdx" }),
  ];
  const all = () => [tree, dead, fresh].map((thing) => reaches.of(thing));
  expect(all()).toEqual([null, null, null]);
  await reaches.bring();
  expect([all(), arrived.mock.calls.length]).toEqual([[150, 150, null], 1]);
  expect(load.mock.calls).toEqual([
    ["Tree.mdx", []],
    ["Tree.mdx", "death"],
    ["New.mdx", []],
  ]);
  await reaches.bring();
  expect([load.mock.calls.length, arrived.mock.calls.length]).toEqual([3, 1]);
});

it("goes by how large the thing's type makes it in Classic, and not in the mode that shows", async () => {
  const reaches = new ClassicReaches(
    async () => reaching(100),
    () => {},
  );
  // Hellscream's Throne in Definitive Edition, whose circle is to be as large as in Classic.
  const throne = footman({
    model: "Throne.mdx",
    scaleX: 1.35,
    scaleY: 1.35,
    limits: {
      cellsX: 0,
      cellsY: 0,
      turns: "freely",
      scales: { least: 0, most: 10, own: 1.35, classic: 0.95 },
    },
  });
  reaches.of(throne);
  await reaches.bring();
  const inClassic = acrossOf({ circle: 0, scaleX: 0.95, scaleY: 0.95 }, 100);
  expect(acrossOf(throne, reaches.of(throne))).toBeCloseTo(inClassic);
});
