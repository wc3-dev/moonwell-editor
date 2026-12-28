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
  console: ["controls", "bridge", "settings"],
  shell: ["controls", "bridge", "settings"],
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
