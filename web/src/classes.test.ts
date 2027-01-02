import { globSync, readFileSync } from "node:fs";
import { createGenerator } from "unocss";
import { expect, it } from "vitest";
import config from "../uno.config.ts";
import { colorKeys } from "./settings/themes/format.ts";
import { cssName } from "./settings/themes/page.ts";

/** The page's own files with what is in them, and the classes' colours. */
const sources = ["uno.config.ts", ...globSync("src/**/*.{svelte,ts,css}")]
  .filter((file) => !file.endsWith(".test.ts"))
  .map((file) => [file, readFileSync(file, "utf8")] as const);

/** What the classes' colours are where the page is served in development, and where it is built. */
async function backgrounds(envMode: "dev" | "build"): Promise<string[]> {
  const generator = await createGenerator({ ...config, envMode });
  const { css } = await generator.generate("bg-field bg-line/50", { preflights: false });
  return [...css.matchAll(/background-color:([^;}]+)/g)].map(([, color = ""]) => color.trim());
}

it("give the theme's colours as they are, mixed only for an opacity, in development too", async () => {
  const built = await backgrounds("build");
  expect(built).toEqual([
    "var(--background-field)",
    "color-mix(in oklab, var(--border-normal) 50%, transparent)",
  ]);
  expect(await backgrounds("dev")).toEqual(built);
});

it("have a rule for every colour that the page names", async () => {
  const generator = await createGenerator(config);
  const colored =
    /(?:^|:)(?:bg|text|border(?:-[trblxy])?|outline|fill|stroke|ring|accent|caret)-[a-z][\w/-]*$/;
  const without: string[] = [];
  let count = 0;
  for (const [file, source] of sources.filter(([file]) => !file.endsWith(".css"))) {
    for (const name of await generator.applyExtractors(source, file)) {
      // The last is a style's.
      if (!colored.test(name) || name === "border-color") continue;
      count++;
      if (!(await generator.parseToken(name))) without.push(`${file}: ${name}`);
    }
  }
  expect(without).toEqual([]);
  expect(count).toBeGreaterThan(500);
});

it("are made of variables that a theme puts on the page", () => {
  const all = new Set(colorKeys.map(cssName));
  const groups = [...new Set(colorKeys.map((key) => key.split(".")[0]))].join("|");
  const named = sources.flatMap(([file, source]) =>
    [...source.matchAll(new RegExp(`var\\((--(?:${groups})-[\\w-]+)`, "g"))].map(
      ([, name = ""]) => ({ file, name }),
    ),
  );
  expect(named.filter(({ name }) => !all.has(name))).toEqual([]);
  expect(named.length).toBeGreaterThan(50);
});
