import type { ThingKind } from "../../bridge/index.ts";
import type { Mark } from "../../mapView/index.ts";
import { thingLooks } from "../looks.ts";
import { tableName } from "../parts/chances.ts";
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

type Numbered = { number: number; name: string };

const lineOf = (kind: string, number: number) => ({ key: `${kind} ${number}`, depth: 1 });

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

  readonly #sought = $derived(this.filter.trim().toLowerCase());

  readonly lines: readonly Line[] = $derived.by(() => {
    const { scene } = this.#editor.drawn;
    const { now } = this.#editor.tables;
    return [
      ...kinds.flatMap((kind) => this.#thingLines(kind)),
      ...this.#markLines("region", scene?.regions ?? []),
      ...this.#markLines("camera", scene?.cameras ?? []),
      ...this.#tableLines("itemTable", now?.items ?? []),
      ...this.#tableLines("randomGroup", now?.groups ?? []),
    ];
  });

  #finds(...names: string[]): boolean {
    return names.some((name) => name.toLowerCase().includes(this.#sought));
  }

  // A heading with the lines under it, while it is open; nothing where there is nothing to count.
  #under(of: Heading, count: number, lines: () => Line[]): Line[] {
    const seeks = this.#sought !== "";
    // One of a table is there to make the first with.
    const always = !seeks && (of === "itemTable" || of === "randomGroup");
    if (count === 0 && !always) return [];
    // What is sought for shows, whatever is closed.
    const open = seeks || !this.#closed.has(of);
    const heading: Line = { key: of, depth: 0, what: "heading", of, count, open };
    return open ? [heading, ...lines()] : [heading];
  }

  #thingLines(kind: ThingKind): Line[] {
    const types = (this.groups.get(kind) ?? []).filter(({ name, typeId }) =>
      this.#finds(name, typeId, thingLooks[kind].name),
    );
    const count = types.reduce((sum, { numbers }) => sum + numbers.length, 0);
    return this.#under(kind, count, () =>
      // There is only one type of start location.
      kind === "startLocation"
        ? types.flatMap(({ numbers }) => numbers.map((number) => thingLine(number, 1)))
        : types.flatMap((type) => this.#typeLines(type)),
    );
  }

  #markLines(kind: Mark["kind"], marks: readonly Numbered[]): Line[] {
    const shown = marks.filter(({ name }) => this.#finds(name));
    return this.#under(kind, shown.length, () =>
      shown.map(({ number, name }) => ({
        ...lineOf(kind, number),
        what: "mark",
        mark: { kind, number },
        name,
      })),
    );
  }

  #tableLines(kind: TableKind, tables: readonly Numbered[]): Line[] {
    const shown = tables.filter((table) => this.#finds(tableName(table)));
    return this.#under(kind, shown.length, () =>
      shown.map((table, at) => {
        const { number } = table;
        const line = lineOf(kind, number);
        // Two can have one number, as another program can write them: the key of the later one has its place too.
        const isTaken = shown.findIndex((each) => each.number === number) < at;
        const key = isTaken ? `${line.key} ${at}` : line.key;
        return { ...line, key, what: "table", table: { kind, number }, name: tableName(table) };
      }),
    );
  }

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

  /** Opens or closes a heading or a type. All headings are open while something is sought for. */
  toggle(line: Line): void {
    if (line.what === "heading") {
      if (this.#sought === "") this.#closed = switched(this.#closed, line.of);
    } else if (line.what === "type") this.#open = switched(this.#open, line.key);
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
