import { expect, it, vi } from "vitest";
import type { MapModel } from "../model/model.ts";
import { footman } from "../testing.ts";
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
