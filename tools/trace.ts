/**
 * Prints an error log of the editor with the page's places in it as the files of `src`: `npm run trace -- errors.log`. The built page's
 * code is packed and its names are gone, so its own places say little. Check out the commit that the editor was built from first: the
 * page is built once more, with a map from its code to the files.
 */
import { execFileSync } from "node:child_process";
import { readdirSync, readFileSync } from "node:fs";
import { SourceMap } from "node:module";
import { join } from "node:path";

const [log] = process.argv.slice(2);
if (!log) throw new Error("Say which log: npm run trace -- errors.log");

const root = join(import.meta.dirname, "..");
const built = join(root, "node_modules", ".cache", "trace");
const vite = join(root, "node_modules", "vite", "bin", "vite.js");
const options = [
  "--outDir",
  built,
  "--emptyOutDir",
  "--sourcemap",
  "hidden",
  "--logLevel",
  "error",
];
execFileSync(process.execPath, [vite, "build", ...options], { cwd: root, stdio: "inherit" });

/** The files are the same, but for the letters after their names. Two can have the same name but for those. */
const nameOf = (file: string) => file.replace(/-[\w-]{8}\.js(\.map)?$/, "");
const files = readdirSync(join(built, "assets")).filter((file) => file.endsWith(".map"));
const maps = Map.groupBy(files, nameOf);

function placesOf(file: string, line: number, column: number): string[] {
  return (maps.get(nameOf(file)) ?? []).flatMap((map) => {
    const read = new SourceMap(JSON.parse(readFileSync(join(built, "assets", map), "utf8")));
    const origin = read.findOrigin(line, column);
    if (!("fileName" in origin)) return [];
    const { columnNumber, fileName, lineNumber } = origin;
    return [`${fileName.replace(/^(\.\.\/)+/, "")}:${lineNumber}:${columnNumber}`];
  });
}

const place = /https?:\/\/[^\s)]*?\/assets\/([^\s/)]+\.js):(\d+):(\d+)/g;
const read = readFileSync(log, "utf8").replace(
  place,
  (all, file, line, column) => placesOf(file, Number(line), Number(column)).join(" or ") || all,
);
process.stdout.write(read);
