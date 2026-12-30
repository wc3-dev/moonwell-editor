import { readdirSync, readFileSync } from "node:fs";
import { join, resolve } from "node:path";
import type { Plugin } from "vite";

const root = join(import.meta.dirname, "..");
const mine = join(import.meta.dirname, "notices");
const packageOf = /^(.*\/node_modules\/(?:@[^/]+\/)?[^/]+)\//;
const texts = /^(licen[cs]e|notice|copying|third-?party)/i;

/** Packages whose files are not in the page, but what they make is. */
const makers = ["unocss"];

/** The folders of the packages whose files went into the page. Monaco's workers are builds of their own, which add to it too. */
const used = new Set<string>();

/** Notes what a build takes from the packages: more than is left of them in the page, as what is not used is dropped later. */
function note(ids: Iterable<string>) {
  for (const id of ids) {
    const folder = packageOf.exec(resolve(root, id.replace("\0", "")).replaceAll("\\", "/"))?.[1];
    if (folder) used.add(folder);
  }
}

const read = (...path: string[]) => readFileSync(join(...path), "utf8").replaceAll("\r\n", "\n");

/** A package's name with its version and licence, and its licence's text; none when it comes without one and there is none of ours. */
function noticeOf(folder: string): [title: string, text: string] {
  const { name, version, license } = JSON.parse(read(folder, "package.json"));
  const files = readdirSync(folder).filter((file) => texts.test(file));
  const said = files.map((file) => read(folder, file).trim());
  if (said.length === 0) {
    const ours = readdirSync(mine).find((file) => {
      const at = file.lastIndexOf("@");
      return (
        at > 0 &&
        file.slice(at) === `@${version}.txt` &&
        name.replace("/", "+").startsWith(file.slice(0, at))
      );
    });
    if (ours) said.push(read(mine, ours).trim());
  }
  return [`${name} ${version} (${license})`, said.join("\n\n")];
}

/** What is no package but was copied into `src/`: a title in the first line, and the text. */
function copied(file: string): [title: string, text: string] {
  const [title = "", ...text] = read(mine, file).split("\n");
  return [title, text.join("\n").trim()];
}

/** For Monaco's workers. */
export const notesPackages = (): Plugin => ({
  name: "notes-packages",
  apply: "build",
  generateBundle() {
    note(this.getModuleIds());
  },
});

/**
 * Puts the licences of everything that the page is made with beside it, as they ask for: `THIRD-PARTY-NOTICES.txt`. `tools/notices/` has
 * the texts that no package brings. One for packages is called by the start of their names, with a `+` for the slash, and their
 * version, so that a new version has to be looked at again. One for something copied into `src/` is called `copied-<name>.txt`.
 */
export const carriesNotices: Plugin = {
  name: "carries-notices",
  apply: "build",
  generateBundle(_, bundle) {
    note(this.getModuleIds());
    note(
      Object.values(bundle).flatMap((file) =>
        file.type === "asset" ? file.originalFileNames : [],
      ),
    );
    for (const name of makers) note([join(root, "node_modules", name, "package.json")]);

    const titles = new Map<string, string[]>();
    for (const [title, text] of [
      ...[...used].map(noticeOf),
      ...readdirSync(mine)
        .filter((file) => file.startsWith("copied-"))
        .map(copied),
    ]) {
      titles.set(text, [...(titles.get(text) ?? []), title].sort());
    }
    const missing = titles.get("");
    if (missing)
      this.error(`No licence text comes with ${missing.join(", ")}. Put it into ${mine}.`);

    const line = "=".repeat(80);
    const source = [
      "The page of the Moonwell Editor is made with what is listed here. Each part is under its own licence.",
      ...[...titles]
        .sort(([, [one = ""]], [, [other = ""]]) =>
          one.toLowerCase() < other.toLowerCase() ? -1 : 1,
        )
        .map(([text, names]) => `${line}\n${names.join("\n")}\n${line}\n\n${text}`),
    ].join("\n\n");
    this.emitFile({ type: "asset", fileName: "THIRD-PARTY-NOTICES.txt", source: `${source}\n` });
  },
};
