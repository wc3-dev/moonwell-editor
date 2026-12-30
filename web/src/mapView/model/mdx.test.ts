import { describe, expect, it } from "vitest";
import { parseMDX } from "war3-model";
import { lookOfGeoset } from "./looks.ts";
import { BoneSets, readModel, sequenceFor, sequenceNamed, skinOf } from "./mdx.ts";

/** An MDX file from the chunks given, each as its tag and its data bytes. */
function mdx(...chunks: [string, number[]][]): Uint8Array<ArrayBuffer> {
  const parts: number[] = [..."MDLX"].map((c) => c.charCodeAt(0));
  for (const [tag, data] of chunks) {
    const size = data.length;
    parts.push(...[...tag].map((c) => c.charCodeAt(0)));
    parts.push(size & 0xff, (size >> 8) & 0xff, (size >> 16) & 0xff, size >>> 24);
    parts.push(...data);
  }
  return new Uint8Array(parts);
}

/** Little-endian bytes: 32-bit numbers, then 4-letter tags as they come. */
function le(...values: (number | string)[]): number[] {
  return values.flatMap((value) =>
    typeof value === "string"
      ? [...value].map((c) => c.charCodeAt(0))
      : [value & 0xff, (value >> 8) & 0xff, (value >> 16) & 0xff, value >>> 24],
  );
}

const zeros = (count: number): number[] => new Array(count).fill(0);

/**
 * A version 1000 geoset of two vertices with a skin chunk whose numbers are `width` bytes each, as the game's files
 * (2) or older Reforged files (1) write it, and tangents unless `tangents` is false; a Classic one without `skin`, whose groups
 * of bones are `groups`.
 */
function geoset(
  skin: number[] | undefined,
  width: 1 | 2,
  tangents = true,
  groups: number[][] = [],
): number[] {
  const bones = groups.flat();
  const data = [
    ...le("VRTX", 2),
    ...new Array(24).fill(0),
    ...le("NRMS", 2),
    ...new Array(24).fill(0),
    ...le("PTYP", 1, 4, "PCNT", 1, 3, "PVTX", 0, "GNDX", 0),
    ...le("MTGC", groups.length, ...groups.map(({ length }) => length)),
    ...le("MATS", bones.length, ...bones),
    ...le(0, 0, 0, 0), // material, selection group, flags, level of detail
    ...new Array(80).fill(0), // name
    ...new Array(28).fill(0), // extent
    ...le(1),
    ...new Array(28).fill(0), // one animation's extent
    ...(skin && tangents ? [...le("TANG", 2), ...new Array(32).fill(0)] : []),
    ...(skin
      ? [
          ...le("SKIN", skin.length),
          ...skin.flatMap((n) => (width === 2 ? [n & 0xff, n >> 8] : [n])),
        ]
      : []),
    ...le("UVAS", 1, "UVBS", 2),
    ...new Array(16).fill(0),
  ];
  return [...le(data.length + 4), ...data];
}

// The game's models are version 1800; war3-model is wc3-dev's fork, which reads them.
describe("war3-model", () => {
  const skin = [3, 1, 0, 0, 200, 55, 0, 0, 2, 0, 0, 0, 255, 0, 0, 0];
  const skins = (file: Uint8Array<ArrayBuffer>) =>
    parseMDX(file.buffer).Geosets.map((each) => each.SkinWeights);

  it("reads a skin of two-byte numbers, as the game's version 1800 files write it", () => {
    const file = mdx(["VERS", le(1800)], ["GEOS", geoset(skin, 2)]);
    expect(skins(file)).toEqual([new Uint8Array(skin)]);
  });

  it("reads a skin of one-byte numbers, with or without tangents, geoset by geoset", () => {
    const file = mdx(["VERS", le(1000)], ["GEOS", [...geoset(skin, 1), ...geoset(skin, 2, false)]]);
    expect(skins(file)).toEqual([new Uint8Array(skin), new Uint8Array(skin)]);
  });

  it("gives no skin for a Classic geoset", () => {
    const file = mdx(["VERS", le(1000)], ["GEOS", [...geoset(undefined, 1), ...geoset(skin, 2)]]);
    expect(skins(file)).toEqual([undefined, new Uint8Array(skin)]);
  });

  it("reads a version 1800 camera, whose size has 3 in its fourth byte", () => {
    const camera = [...le("Portrait"), ...new Array(72).fill(0), ...new Array(36).fill(0)];
    const file = mdx(
      ["VERS", le(1800)],
      ["CAMS", [...le((4 + camera.length) | 0x3000000), ...camera]],
    );
    expect(parseMDX(file.buffer).Cameras.map((each) => each.Name)).toEqual(["Portrait"]);
  });

  it("reads a version 1800 light, with its seven numbers more", () => {
    const node = [...le(96, "Sun"), ...new Array(77).fill(0), ...le(0, -1, 0x200)];
    // The type, the number more, the attenuation, colour, intensity, ambient colour and intensity, the six more.
    const numbers = new Float32Array([80, 200, 1, 1, 1, 1, 1, 1, 1, 0.5, 0, 0, 0, 0, 0, 0]);
    const light = [...node, ...le(1, 0), ...new Uint8Array(numbers.buffer)];
    const file = mdx(["VERS", le(1800)], ["LITE", [...le(4 + light.length), ...light]]);
    const [sun] = parseMDX(file.buffer).Lights;
    expect(sun?.AttenuationEnd).toBe(200);
    expect(sun?.AmbIntensity).toBe(0.5);
  });
});

describe("readModel", () => {
  it("reads a model whose cameras war3-model cannot", () => {
    const camera = [...le("Portrait"), ...new Array(72).fill(0), ...new Array(36).fill(0)];
    const unknown = [...camera, ...le("ABCD", 1)];
    const chunks: [string, number[]][] = [
      ["VERS", le(1800)],
      ["CAMS", [...le(4 + unknown.length), ...unknown]],
      ["GEOS", geoset(undefined, 1)],
    ];
    expect(() => parseMDX(mdx(...chunks).buffer)).toThrow(/camera/i);
    const read = readModel(mdx(...chunks));
    expect(read.Geosets).toHaveLength(1);
    expect(read.Cameras).toEqual([]);
  });

  it("reads one that is among others in the same memory", () => {
    const file = mdx(["VERS", le(1000)], ["GEOS", geoset(undefined, 1)]);
    const memory = new Uint8Array(file.length + 48);
    memory.set(file, 16);
    expect(readModel(memory.subarray(16, 16 + file.length)).Geosets).toHaveLength(1);
  });

  it("comes to an end with a chunk of any size, and keeps what comes before it", () => {
    const good = mdx(["VERS", le(1000)], ["GEOS", geoset(undefined, 1)]);
    // -8 led back to the chunk itself, and the others to what is before it.
    for (const size of [-8, -(good.length - 4), -4, 100, 2147483647]) {
      const bad = new Uint8Array([...good, ...le("INFO", size)]);
      expect(readModel(bad).Geosets).toHaveLength(1);
    }
  });

  it("reads a model with chunks that the view has no use for, or that its version does not have", () => {
    // A ribbon: its node, twelve numbers, and one key of its colour.
    const ribbon = [...le(96), ...zeros(80), ...le(0, -1, 0x4000), ...zeros(52)];
    const keyed = [...ribbon, ...le("KRCO", 1, 0, -1, 0, 0, 0, 0)];
    const whole = (more: [string, number[]]) =>
      readModel(mdx(["VERS", le(800)], more, ["GLBS", le(500)]));
    for (const more of [
      ["RIBB", [...le(keyed.length + 4), ...keyed]],
      ["BPOS", le(0)],
      ["FAFX", zeros(340)],
      ["CORN", le(4)],
    ] as [string, number[]][]) {
      expect(whole(more).GlobalSequences).toEqual([500]);
    }
    // Other nodes may hang on a ribbon.
    for (const each of [ribbon, keyed]) {
      const [trail] = whole(["RIBB", [...le(each.length + 4), ...each]]).Nodes;
      expect(trail?.Flags).toBe(0x4000);
    }
  });

  it("keeps the groups of bones after one that has none", () => {
    const groups = [[], [7], [], [8, 9], []];
    const file = mdx(["VERS", le(1000)], ["GEOS", geoset(undefined, 1, true, groups)]);
    expect(readModel(file).Geosets[0]?.Groups).toEqual(groups);
  });

  it("reads a layer with a track that its version does not have", () => {
    const glow = le("KMTE", 1, 0, -1, 0, 0);
    const layer = [...le(28 + glow.length, 0, 0, 0, -1, 0, 0x3f800000), ...glow];
    const material = [...le(0, 0, "LAYS", 1), ...layer];
    const file = mdx(["VERS", le(800)], ["MTLS", [...le(material.length + 4), ...material]]);
    expect(readModel(file).Materials[0]?.Layers).toHaveLength(1);
  });

  it.each([
    ["Cyrillic", [...new TextEncoder().encode("Текстура.blp")], "Текстура.blp"],
    ["Chinese", [...new TextEncoder().encode("皮肤.blp")], "皮肤.blp"],
    ["what is left behind its end", le("skin.blp\0ld\\x"), "skin.blp"],
    ["letters that are not UTF-8", [0xe9, ...le(".blp")], "é.blp"],
  ])("reads paths with %s", (_, name, wanted) => {
    /** A text of a fixed length. */
    const text = (length: number) => [...name, ...zeros(length - name.length)];
    const texture = [...zeros(4), ...text(260), ...zeros(4)];
    const node = [...le(96), ...zeros(80), ...le(0, -1, 0x800)];
    const attachment = [...node, ...text(260), ...zeros(4)];
    const { Textures, Attachments } = readModel(
      mdx(
        ["VERS", le(800)],
        ["TEXS", texture],
        ["ATCH", [...le(attachment.length + 4), ...attachment]],
      ),
    );
    expect([Textures[0]?.Image, Attachments?.[0]?.Path]).toEqual([wanted, wanted]);
  });

  it("throws for what is no model", () => {
    expect(() => readModel(new Uint8Array([1, 2, 3, 4, 5, 6, 7, 8]))).toThrow();
  });
});

describe("readModel of MDL text", () => {
  const read = (text: string) => readModel(new TextEncoder().encode(text));
  const version = (number: number) => `Version {\n\tFormatVersion ${number},\n}\n`;
  const sequences = 'Sequences 1 {\n\tAnim "Stand // 1" {\n\t\tInterval { 0, 1000 },\n\t}\n}\n';

  it("keeps all of it, whatever empty lines and comments it has", () => {
    const text = version(800) + sequences;
    for (const start of ["", "\n", "// Made by a tool\n\n", '\r\n//\r\n// "\r\n']) {
      expect(read(start + text).Sequences.map(({ Name }) => Name)).toEqual(["Stand // 1"]);
    }
    expect(read(text.replaceAll("\n", " // a note }\n")).Sequences).toHaveLength(1);
  });

  it("reads the comments World Editor writes behind the matrices of a BindPose", () => {
    const matrix = "{ 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0 }, // 0";
    const pose = `BindPose {\n\tMatrices 1 {\n\t\t${matrix}\n\t}\n}\n`;
    expect(read(version(1800) + pose + sequences).Sequences).toHaveLength(1);
  });

  it("reads a particle emitter of other models before another node", () => {
    const { Nodes } = read(
      [
        version(800),
        'ParticleEmitter "Sparks" { ObjectId 0, EmitterUsesMDL, static EmissionRate 1, Particle { static LifeSpan 1, Path "x.mdl", } }',
        'EventObject "SNDx" { ObjectId 1, EventTrack 1 { 10, } }',
        "PivotPoints 2 { { 1, 2, 3 }, { 4, 5, 6 }, }",
      ].join("\n"),
    );
    expect(Nodes.map((node) => Array.from(node?.PivotPoint ?? []))).toEqual([
      [1, 2, 3],
      [4, 5, 6],
    ]);
  });

  it("reads what a node does not take from its parent, one thing or more", () => {
    const flags = (words: string, kind = "Bone") =>
      read(`${version(800)}${kind} "Root" { ObjectId 0, DontInherit { ${words} }, }\n`).Nodes[0]
        ?.Flags;
    expect(flags("Rotation")).toBe(256 | 2);
    expect(flags("Rotation, Scaling")).toBe(256 | 2 | 4);
    expect((flags("Translation, Rotation, Scaling", "ParticleEmitter2") ?? 0) & 7).toBe(7);
  });

  it("has the colours of its geosets as an MDX file does", () => {
    const colorOf = (color: string) => {
      const model = read(`${version(800)}GeosetAnim { static Alpha 1, ${color} GeosetId 0, }\n`);
      return lookOfGeoset(model, 0).at({
        ...{ from: 0, to: 1, at: 0 },
        held: false,
        globals: [],
        time: 0,
      });
    };
    // Blue comes first.
    expect(colorOf("static Color { 0, 0.5, 1 },")).toEqual([1, 0.5, 0, 1]);
    expect(colorOf("Color 1 { Linear, 0: { 0, 0.5, 1 }, }")).toEqual([1, 0.5, 0, 1]);
    expect(colorOf("")).toEqual([1, 1, 1, 1]);
  });
});

describe("skinOf", () => {
  const vertices = new Float32Array(6);

  it("moves a Classic vertex by the mean of its group's bones, however many they are", () => {
    const sets = new BoneSets();
    const skin = skinOf(
      { Vertices: vertices, VertexGroup: [1, 0], Groups: [[7], [2, 3, 4, 5, 6]] },
      sets,
    );
    expect(sets.list).toEqual([[2, 3, 4, 5, 6], [7]]);
    expect(Array.from(skin.bones)).toEqual([0, 0, 0, 0, 1, 0, 0, 0]);
    expect(Array.from(skin.weights)).toEqual([255, 0, 0, 0, 255, 0, 0, 0]);
  });

  it("moves an HD vertex by its own bones, from the geoset's list of them", () => {
    const sets = new BoneSets();
    const SkinWeights = new Uint8Array([1, 0, 0, 0, 200, 55, 0, 0, 1, 9, 0, 0, 255, 0, 0, 0]);
    const skin = skinOf(
      { Vertices: vertices, VertexGroup: [0, 0], Groups: [[300], [4]], SkinWeights },
      sets,
    );
    expect(sets.list).toEqual([[4], [300]]);
    expect(Array.from(skin.bones)).toEqual([0, 1, 0, 0, 0, 0, 0, 0]);
    expect(Array.from(skin.weights)).toEqual([200, 55, 0, 0, 255, 0, 0, 0]);
  });

  it("has the bones that count first, by the first of which a vertex turns to the camera", () => {
    const sets = new BoneSets();
    const Groups = [[7], [4], [5]];
    const SkinWeights = new Uint8Array([0, 1, 0, 2, 0, 200, 0, 55, 0, 0, 0, 0, 255, 0, 0, 0]);
    const skin = skinOf({ Vertices: vertices, VertexGroup: [0, 0], Groups, SkinWeights }, sets);
    expect(sets.list).toEqual([[4], [5], [7]]);
    expect(Array.from(skin.bones)).toEqual([0, 1, 0, 0, 2, 0, 0, 0]);
    expect(Array.from(skin.weights)).toEqual([200, 55, 0, 0, 255, 0, 0, 0]);
  });

  it("shares the sets between a model's geosets", () => {
    const sets = new BoneSets();
    const geoset = { Vertices: vertices, VertexGroup: [0, 0], Groups: [[1, 2]] };
    skinOf(geoset, sets);
    skinOf(geoset, sets);
    expect(sets.list).toHaveLength(1);
  });
});

describe("sequenceNamed", () => {
  it("finds the one with the name, or else the first with its words", () => {
    const names = ["Stand - 1", "Stand - 2", "Birth", "Stand Work"];
    expect(sequenceNamed(names, "stand - 2")).toBe(1);
    expect(sequenceNamed(names, "Stand")).toBe(0);
    expect(sequenceNamed(names, "Work Stand")).toBe(-1);
    expect(sequenceNamed(names, "Death")).toBe(-1);
  });
});

describe("sequenceFor", () => {
  it("picks the first plain Stand", () => {
    expect(sequenceFor(["Walk", "Stand Work", "Stand - 1", "Stand - 2"], "stand")).toBe(2);
    expect(sequenceFor(["Birth", "stand"], "stand")).toBe(1);
  });

  it("picks the one with most of the words wanted, and the fewest others", () => {
    const names = [
      "Stand",
      "Stand Upgrade First",
      "Stand Work Upgrade First",
      "Stand Upgrade Second",
    ];
    expect(sequenceFor(names, "stand", ["upgrade", "first"])).toBe(1);
    expect(sequenceFor(names, "stand", ["upgrade", "second"])).toBe(3);
    expect(sequenceFor(names, "stand", ["alternate"])).toBe(0);
  });

  it("knows a Stand by its word anywhere in the name", () => {
    const names = [
      "Birth",
      "Attack Stand Ready First",
      "Stand 1",
      "Attack Stand Ready Upgrade First",
      "Stand 2",
    ];
    expect(sequenceFor(names, "stand")).toBe(2);
    expect(sequenceFor(names, "stand", ["first"])).toBe(1);
    expect(sequenceFor(names, "stand", ["upgrade", "first"])).toBe(3);
    expect(sequenceFor(["Walk", "Cinematic Stand", "Stand Ready"], "stand")).toBe(2);
  });

  it("falls back to the first sequence for a Stand, and to none for another", () => {
    expect(sequenceFor(["Birth", "Death"], "stand")).toBe(0);
    expect(sequenceFor(["Birth", "Death"], "death")).toBe(1);
    expect(sequenceFor(["Stand"], "death")).toBe(-1);
    expect(sequenceFor([], "stand")).toBe(-1);
  });
});
