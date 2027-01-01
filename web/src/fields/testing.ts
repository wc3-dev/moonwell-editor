import { SvelteMap } from "svelte/reactivity";
import {
  type AssetKind,
  type ChoiceList,
  connect,
  type FieldView,
  type GraphicsMode,
  type ImportedFile,
  type Kind,
  type NewValue,
  type ObjectView,
  type TreeEntry,
} from "../bridge/index.ts";
import { answered, FakeCore, mapAt } from "../bridge/testing.ts";
import type { Shell } from "../controls/index.ts";
import type { ObjectLists } from "../lists/index.ts";
import { FieldPanel, type FieldsHost, type HasFields } from "./panel.svelte.ts";

/** A file of the map's for a test, which gives only what it cares about. */
export const importOf = (name: string, more: Partial<ImportedFile> = {}): ImportedFile => ({
  path: name,
  name,
  mode: "any",
  teen: false,
  locale: "",
  kind: /\.md[lx]$/i.test(name) ? "model" : "picture",
  size: 1024,
  ...more,
});

/** A field for a test, which gives only what it cares about. */
export function fieldOf(given: Partial<FieldView> & { id: string }): FieldView {
  return {
    label: given.id,
    category: "stats",
    sort: "",
    type: "int",
    choice: null,
    listOf: null,
    level: 0,
    value: "0",
    base: given.value ?? "0",
    changed: false,
    skin: false,
    warning: null,
    modes: null,
    asset: null,
    meta: null,
    data: 0,
    maxLength: null,
    fileNames: null,
    baseFileNames: null,
    ...given,
  };
}

/** A Footman with these fields. */
export function unitOf(fields: FieldView[], given: Partial<ObjectView> = {}): ObjectView {
  return {
    kind: "unit",
    id: "hfoo",
    baseId: null,
    name: "Footman",
    chain: [],
    levels: 0,
    readOnly: null,
    fields,
    otherNumbers: {},
    ...given,
  };
}

/** The map's gameplay constants with these fields. */
export function constantsOf(fields: FieldView[]): HasFields {
  return { kind: "constants", id: "", name: "Gameplay Constants", readOnly: null, fields };
}

/** A list of values, from each value's label. */
export function choicesOf(
  labels: Record<string, string>,
  { flags = false, store = "string" }: Partial<Pick<ChoiceList, "flags" | "store">> = {},
): ChoiceList {
  const entries = Object.entries(labels).map(([value, label]) => ({
    value,
    label,
    alternates: [],
    group: null,
    hidden: false,
  }));
  return { flags, store, entries };
}

type AskedFiles = { kind: AssetKind; mode: GraphicsMode };

/** The page round an object's fields. It takes every edit as the core does, until the test gives it another `reply`. */
export class FakePage implements FieldsHost {
  readonly panel: FieldPanel;
  /** The edits the fields sent. */
  readonly sent: NewValue[][] = [];
  /** The id of the object that each was for. */
  readonly edited: string[] = [];
  /** The objects they opened. */
  readonly opened: string[] = [];
  /** What the status bar said. */
  readonly said: { text: string; warn: boolean }[] = [];
  readonly #shown = new SvelteMap<"object", HasFields>();

  constructor(
    object: HasFields,
    {
      choices = {},
      objects = {},
      files = () => [],
      imports = [],
    }: {
      choices?: Record<string, ChoiceList>;
      objects?: Partial<Record<Kind, TreeEntry[]>>;
      /** The game's icons or models in a graphics mode. */
      files?: (asked: AskedFiles) => string[];
      /** The files that the map has besides its own. */
      imports?: ImportedFile[];
    } = {},
  ) {
    this.object = object;
    connect(
      new FakeCore(({ command, args }) => {
        if (command === "gameData.choices") return answered(choices);
        if (command === "imports.list") return answered({ files: imports, problem: null });
        return answered(command === "assets.list" ? files(args as AskedFiles) : null);
      }),
    );
    const parts = {};
    const shell: Shell = {
      map: {
        id: 1,
        info: mapAt("A"),
        state: { dirty: false, canUndo: false, canRedo: false, title: null, options: null, parts },
      },
      opening: false,
      problems: [],
      warnings: [],
      facts: [],
      beforeSave: async () => {},
      openMap: async () => {},
      say: (text, { warn = false } = {}) => this.said.push({ text, warn }),
      keyOf: (command) => ({ copy: "Ctrl C", paste: "Ctrl V" })[command] ?? "",
      hasKey: () => false,
      visit: () => {},
      show: () => {},
      showSettings: () => {},
      shows: () => true,
      unfold: () => {},
      showObject: null,
      showSound: null,
      usedBy: null,
      mapBeside: null,
      importer: null,
    };
    const lists = {
      of: (kind: Kind) => objects[kind] ?? null,
      find: (kind: Kind, id: string) => objects[kind]?.find((entry) => entry.id === id),
      findIn: (_list: unknown, id: string) =>
        (Object.entries(objects) as [Kind, TreeEntry[]][])
          .flatMap(([kind, entries]) => entries.map((entry) => ({ kind, entry })))
          .find(({ entry }) => entry.id === id),
      problem: () => "",
      search: () => [],
    };
    this.panel = new FieldPanel(shell, lists as unknown as ObjectLists, this);
  }

  get object(): HasFields | null {
    return this.#shown.get("object") ?? null;
  }
  set object(object: HasFields) {
    this.#shown.set("object", object);
  }

  /** Gives fields other values, as an edit, an undo or a redo does. */
  change(values: NewValue[]): void {
    const { object } = this;
    if (!object) return;
    const fields = object.fields.map((field) => {
      const given = values.find((each) => each.field === field.id && each.level === field.level);
      if (!given) return { ...field };
      return { ...field, value: given.value ?? field.base, changed: given.value !== null };
    });
    this.object = { ...object, fields };
  }

  reply = async (values: NewValue[]): Promise<string | null> => {
    this.change(values);
    return null;
  };

  setOf({ id }: Pick<HasFields, "id">, values: NewValue[]): Promise<string | null> {
    this.sent.push(values);
    this.edited.push(id);
    return this.reply(values);
  }

  open(kind: Kind, id: string): void {
    this.opened.push(`${kind} ${id}`);
  }
}
