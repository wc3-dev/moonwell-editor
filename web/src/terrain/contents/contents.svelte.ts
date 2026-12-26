import type { ThingKind } from "../../bridge/index.ts";
import type { Mark } from "../../mapView/index.ts";
import { thingLooks } from "../looks.ts";
import type { TableKind, TableMark } from "../tables.svelte.ts";
import type { TerrainEditor } from "../terrain.svelte.ts";
import { type Groups, groupsOf, type TypeGroup } from "./groups.ts";

/** What the contents have a heading for. */
export type Heading = ThingKind | Mark["kind"] | TableKind;

/** A line of the contents. A heading and a type have others under them while they are open. */
export type Line = { key: string; depth: number } & (
  | { what: "heading"; of: Heading; count: number; open: boolean }
  | {
      what: "type";
      kind: ThingKind;
      typeId: string;
      name: string;
      numbers: number[];
      open: boolean;
    }
  | { what: "thing"; number: number }
  | { what: "mark"; mark: Mark; name: string }
  | { what: "table"; table: TableMark; name: string }
);

const kinds: readonly ThingKind[] = ["startLocation", "unit", "item", "destructable", "doodad"];

/** All that the map has to pick from: the placed things by their kind and type, the regions and cameras, and the tables. */
export class MapContents {
  readonly #editor: TerrainEditor;
  filter = $state("");
  // The headings are open until they are closed, and the types the other way round: a type can have thousands.
  #closed = $state.raw<ReadonlySet<Heading>>(new Set());
  #open = $state.raw<ReadonlySet<string>>(new Set());

  /** The heading that the user asks for, until it is in view. */
  asked = $state.raw<Heading | null>(null);

  constructor(editor: TerrainEditor) {
    this.#editor = editor;
  }

  /** Anew only when things came, went or changed type. */
  readonly groups: Groups = $derived.by(() => groupsOf(this.#editor.drawn.roster.values()));

  readonly lines: readonly Line[] = $derived.by(() => {
    const { scene } = this.#editor.drawn;
    const sought = this.filter.trim().toLowerCase();
    const found = (...names: string[]) =>
      sought === "" || names.some((name) => name.toLowerCase().includes(sought));
    const lines: Line[] = [];

    const add = (of: Heading, count: number, under: () => Line[]) => {
      // One of a table is there to make the first with.
      const always = sought === "" && (of === "itemTable" || of === "randomGroup");
      if (count === 0 && !always) return;
      // What is sought for shows, whatever is closed.
      const open = sought !== "" || !this.#closed.has(of);
      lines.push({ key: of, depth: 0, what: "heading", of, count, open });
      if (open) lines.push(...under());
    };

    for (const kind of kinds) {
      const types = (this.groups.get(kind) ?? []).filter(({ name, typeId }) =>
        found(name, typeId, thingLooks[kind].name),
      );
      const count = types.reduce((sum, { numbers }) => sum + numbers.length, 0);
      add(kind, count, () =>
        // There is only one type of start location.
        kind === "startLocation"
          ? types.flatMap(({ numbers }) => numbers.map((number) => thingLine(number, 1)))
          : types.flatMap((type) => this.#typeLines(type)),
      );
    }
    for (const [kind, marks] of [
      ["region", scene?.regions ?? []],
      ["camera", scene?.cameras ?? []],
    ] as const) {
      const shown = marks.filter(({ name }) => found(name));
      add(kind, shown.length, () =>
        shown.map(({ number, name }) => ({
          key: `${kind} ${number}`,
          depth: 1,
          what: "mark",
          mark: { kind, number },
          name,
        })),
      );
    }
    const { now } = this.#editor.tables;
    for (const [kind, tables] of [
      ["itemTable", now?.items ?? []],
      ["randomGroup", now?.groups ?? []],
    ] as const) {
      const shown = tables.filter(({ name }) => found(name));
      add(kind, shown.length, () =>
        shown.map(({ number, name }) => ({
          key: `${kind} ${number}`,
          depth: 1,
          what: "table",
          table: { kind, number },
          name: name || `${number + 1}`,
        })),
      );
    }
    return lines;
  });

  #typeLines({ kind, typeId, name, numbers }: TypeGroup): Line[] {
    const key = `${kind} ${typeId}`;
    const open = this.#open.has(key);
    const type: Line = { key, depth: 1, what: "type", kind, typeId, name, numbers, open };
    return open ? [type, ...numbers.map((number) => thingLine(number, 2))] : [type];
  }

  /** Has a heading come into view, with what is under it. */
  reveal(of: Heading): void {
    this.filter = "";
    if (this.#closed.has(of)) this.#closed = switched(this.#closed, of);
    this.asked = of;
  }

  /** Opens or closes a heading or a type. */
  toggle(line: Line): void {
    if (line.what === "heading") this.#closed = switched(this.#closed, line.of);
    else if (line.what === "type") this.#open = switched(this.#open, line.key);
  }

  /** The line that stands for a thing on the map: its own, or while that is closed its type's or its kind's; -1 for none. */
  lineOf(number: number): number {
    const thing = this.#editor.drawn.things.get(number);
    if (!thing) return -1;
    const type = `${thing.kind} ${thing.typeId}`;
    const at = (key: string) => this.lines.findIndex((line) => line.key === key);
    return [`thing ${number}`, type, thing.kind].map(at).find((line) => line >= 0) ?? -1;
  }
}

function thingLine(number: number, depth: number): Line {
  return { key: `thing ${number}`, depth, what: "thing", number };
}

function switched<Of>(all: ReadonlySet<Of>, one: Of): ReadonlySet<Of> {
  const others = new Set(all);
  if (!others.delete(one)) others.add(one);
  return others;
}
