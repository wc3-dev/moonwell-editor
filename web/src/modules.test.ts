import { readdirSync, readFileSync } from "node:fs";
import { dirname, join, relative, resolve } from "node:path";
import { describe, expect, it } from "vitest";

/** What each module may use besides itself (docs/dev.md, "Modules"). */
const modules: Record<string, string[]> = {
  controls: ["bridge"],
  bridge: ["controls"],
  settings: ["controls", "bridge"],
  lists: ["controls", "bridge", "settings"],
  values: ["controls", "bridge", "lists"],
  fields: ["controls", "bridge", "settings", "lists", "values", "modelPreview"],
  mapView: ["bridge"],
  modelPreview: ["controls", "bridge", "settings", "mapView"],
  tooltips: ["controls", "bridge", "settings", "lists", "fields"],
  objects: [
    "controls",
    "bridge",
    "settings",
    "lists",
    "values",
    "fields",
    "modelPreview",
    "tooltips",
  ],
  files: ["controls", "bridge", "settings", "lists", "values", "modelPreview"],
  scripts: ["controls", "bridge", "settings"],
  sounds: ["controls", "bridge", "settings", "values"],
  functions: ["controls", "bridge", "lists"],
  triggers: ["controls", "bridge", "settings", "lists", "functions", "scripts"],
  terrain: ["controls", "bridge", "settings", "lists", "values", "mapView"],
  ai: ["controls", "bridge", "settings", "lists", "values", "functions", "scripts"],
  campaign: ["controls", "bridge", "settings", "values", "fields"],
  mapSettings: ["controls", "bridge", "settings", "lists", "values", "fields", "campaign"],
  console: ["controls", "bridge", "settings"],
  shell: ["controls", "bridge", "settings"],
};

/**
 * Whose messages each module sends (docs/dev.md, "The bridge"): all those of its own subjects, and of another's those named here, which
 * only read. A module that is not here sends none.
 */
const messages: Record<string, { own?: string[]; reads?: Record<string, string[]> }> = {
  settings: { own: ["settings"] },
  lists: { reads: { objects: ["tree"] } },
  fields: { reads: { gameData: ["choices"], assets: ["list"], imports: ["list"] } },
  objects: { own: ["objects"] },
  files: { own: ["imports"], reads: { map: ["current"] } },
  // A script is one of the map's triggers.
  scripts: { own: ["triggers"] },
  triggers: { own: ["triggers"] },
  sounds: { own: ["sounds"], reads: { imports: ["list"] } },
  terrain: { own: ["terrain", "light"] },
  ai: { own: ["ai"], reads: { imports: ["uses"] } },
  campaign: { own: ["campaign"] },
  mapSettings: { own: ["mapSettings"] },
  console: { own: ["terminal", "play"] },
  shell: { own: ["map", "newMap", "window", "updates", "gameData", "settings"] },
};

type Import = { file: string; from: string; module: string | undefined };

const src = import.meta.dirname;

/** The module a path in `src/` is in; undefined for the files beside the modules. */
function moduleOf(path: string): string | undefined {
  const parts = relative(src, path).split(/[\\/]/);
  return parts.length > 1 ? parts[0] : undefined;
}

function filesIn(folder: string): string[] {
  return readdirSync(folder, { withFileTypes: true }).flatMap((entry) => {
    const path = join(folder, entry.name);
    if (entry.isDirectory()) return filesIn(path);
    return /\.(ts|svelte|css)$/.test(entry.name) ? [path] : [];
  });
}

function importsOf(file: string): Import[] {
  const code = readFileSync(file, "utf8");
  return [...code.matchAll(/(?:\bfrom|\bimport|\bimport\(|@import)\s*"([^"]+)"/g)].map((match) => ({
    file,
    from: match[1] ?? "",
    module: moduleOf(file),
  }));
}

type Message = { file: string; module: string | undefined; subject: string; message: string };

/** The messages that a file sends, as `part("map").open` or by a name for the part; `*` where it does something else with that. */
function messagesOf(file: string): Message[] {
  const code = readFileSync(file, "utf8").replace(/\/\*[\s\S]*?\*\/|\/\/[^\n]*/g, "");
  const module = moduleOf(file);
  const parts = [...code.matchAll(/(?:([#\w]+)\s*=\s*)?\bpart\("(\w+)"\)(?:\s*\.(\w+))?/g)];
  const told = [...code.matchAll(/\btell\(\s*"(\w+)",\s*"(\w+)"/g)];
  return [
    ...parts.flatMap(([, name, subject = "", direct]) => {
      if (direct || !name) return [{ file, module, subject, message: direct ?? "*" }];
      const uses = [
        ...code.matchAll(
          new RegExp(`(?<![\\w#"])(?<!(?<!this)\\.)${name}\\b(?!"|\\s*[=:])(?:\\.(\\w+))?`, "g"),
        ),
      ];
      return uses.map(([, message = "*"]) => ({ file, module, subject, message }));
    }),
    ...told.map(([, subject = "", message = ""]) => ({ file, module, subject, message })),
  ];
}

const imports = filesIn(src).flatMap(importsOf);
const isTest = (file: string) => file.endsWith(".test.ts") || file.endsWith("testing.ts");
const shown = ({ file, from }: Import) => `${relative(src, file)} imports ${from}`;

describe("the modules", () => {
  it("are the folders of src, each with its list", () => {
    const folders = readdirSync(src, { withFileTypes: true }).filter((entry) =>
      entry.isDirectory(),
    );
    expect(folders.map((folder) => folder.name).sort()).toEqual(Object.keys(modules).sort());
    expect(imports.length).toBeGreaterThan(50);
  });

  it("import only the modules on their list, each by its index.ts", () => {
    const wrong = imports.filter(({ file, from, module }) => {
      if (!module || !from.startsWith(".")) return false;
      const target = resolve(dirname(file), from);
      const other = moduleOf(target);
      if (other === module) return false;
      if (!other || !modules[module]?.includes(other)) return true;
      const doors = isTest(file) ? ["index.ts", "testing.ts"] : ["index.ts"];
      return !doors.some((door) => target === join(src, other, door));
    });
    expect(wrong.map(shown)).toEqual([]);
  });

  it("go in no circle, but for the controls and the bridge", () => {
    const reached = (from: string, seen = new Set<string>()): Set<string> => {
      for (const next of modules[from] ?? []) {
        if (seen.has(next)) continue;
        seen.add(next);
        reached(next, seen);
      }
      return seen;
    };
    const inCircle = Object.keys(modules).filter((module) => reached(module).has(module));
    // The two are to come apart: what of the controls needs the bridge goes to a module over both.
    expect(inCircle).toEqual(["controls", "bridge"]);
  });

  it("send the messages of their own subjects, and of others only what reads", () => {
    const sent = filesIn(src)
      .filter((file) => !isTest(file) && moduleOf(file) !== "bridge")
      .flatMap(messagesOf);
    const wrong = sent.filter(({ module = "", subject, message }) => {
      const { own = [], reads = {} } = messages[module] ?? {};
      return !own.includes(subject) && !reads[subject]?.includes(message);
    });
    expect(
      wrong.map(
        ({ file, subject, message }) => `${relative(src, file)} sends ${subject}.${message}`,
      ),
    ).toEqual([]);
    // What is allowed and not done is taken off the list.
    const does = (of: string, by: string, message?: string) =>
      sent.some(
        (each) =>
          each.module === by &&
          each.subject === of &&
          (message === undefined || each.message === message),
      );
    const idle = Object.entries(messages).flatMap(([module, { own = [], reads = {} }]) => [
      ...own.filter((subject) => !does(subject, module)).map((subject) => [module, subject]),
      ...Object.entries(reads).flatMap(([subject, names]) =>
        names.filter((name) => !does(subject, module, name)).map((name) => [module, subject, name]),
      ),
    ]);
    expect(idle).toEqual([]);
  });

  it("leave the bridge package to the bridge", () => {
    const wrong = imports.filter(
      ({ from, module }) =>
        from.startsWith("@wc3-dev/moonwell-editor-bridge") && module !== "bridge",
    );
    expect(wrong.map(shown)).toEqual([]);
  });

  it("leave what is for tests to the tests", () => {
    const wrong = imports.filter(({ file, from }) => from.endsWith("/testing.ts") && !isTest(file));
    expect(wrong.map(shown)).toEqual([]);
  });
});
