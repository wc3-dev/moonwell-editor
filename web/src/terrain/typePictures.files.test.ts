// @vitest-environment jsdom
import { expect, it, vi } from "vitest";
import { connect, filesChanged, mapRead } from "../bridge/index.ts";
import { answered, FakeCore, mapAt } from "../bridge/testing.ts";
import { footman } from "../mapView/testing.ts";
import { TypePictures } from "./typePictures.svelte.ts";

const model = (height: number) => `Version { FormatVersion 800, }
Model "Sign" { NumGeosets 1, NumBones 1, BlendTime 150, }
Sequences 1 { Anim "Stand" { Interval { 0, 1000 }, } }
Textures 1 { Bitmap { Image "Skin.dds", } }
Materials 1 { Material { Layer { FilterMode None, static TextureID 0, } } }
Geoset {
  Vertices 3 { { 0, 0, 0 }, { 50, 0, 0 }, { 0, 0, ${height} }, }
  Normals 3 { { 0, -1, 0 }, { 0, -1, 0 }, { 0, -1, 0 }, }
  TVertices 3 { { 0, 0 }, { 1, 0 }, { 0, 1 }, }
  VertexGroup { 0, 0, 0, }
  Faces 1 3 { Triangles { { 0, 1, 2 }, } }
  Groups 1 1 { Matrices { 0 }, }
  MaterialID 0,
  SelectionGroup 0,
}
Bone "Bone" { ObjectId 0, GeosetId 0, GeosetAnimId None, }
PivotPoints 1 { { 0, 0, 0 }, }`;

/** Every number that went into a buffer on the card. */
const sent: number[] = [];
const calls: Record<string, unknown> = {
  isContextLost: () => false,
  getExtension: () => null,
  getProgramParameter: () => true,
  bufferSubData: (_: number, _at: number, bytes: Uint8Array) =>
    sent.push(...new Float32Array(bytes.buffer)),
  readPixels: (...given: unknown[]) => (given.at(-1) as Uint8Array).set([255]),
};
const gl = new Proxy(
  {},
  { get: (_, name: string) => calls[name] ?? (() => (name.startsWith("create") ? {} : null)) },
);
HTMLCanvasElement.prototype.getContext = (() => gl) as never;
HTMLCanvasElement.prototype.toDataURL = () => "data:picture";

it.each([
  ["an import", () => filesChanged(["Sign.mdl", "Skin.dds"])],
  ["another map was opened", () => mapRead(1)],
])("a picture is of the files as they are after %s", async (_, change) => {
  sent.length = 0;
  const files = new Map([["Sign.mdl", model(100)]]);
  const asked: string[] = [];
  const core = new FakeCore(() => answered({ samples: [footman({ model: "Sign.mdl" })] }));
  core.read = async (address, use) => {
    const [path = ""] = /Sign\.mdl|Skin\.dds/.exec(address) ?? [];
    asked.push(path);
    const text = files.get(path);
    return text === undefined ? null : use(new TextEncoder().encode(text));
  };
  connect(core);
  const state = {
    dirty: false,
    canUndo: false,
    canRedo: false,
    title: null,
    options: null,
    parts: {},
  };
  const pictures = new TypePictures({ map: { id: 1, info: mapAt("C:\\Maps\\Sample"), state } });
  const draw = async () => {
    pictures.want("doodad", "sign", document.body);
    await vi.waitFor(() => expect(pictures.get("doodad", "sign")).toBe("data:picture"));
  };
  await draw();
  expect(sent).toContain(100);
  files.set("Sign.mdl", model(300));
  files.set("Skin.dds", "a texture");
  change();
  await draw();
  expect.soft(sent).toContain(300);
  expect.soft(asked).toEqual(["Sign.mdl", "Skin.dds", "Sign.mdl", "Skin.dds"]);
});
