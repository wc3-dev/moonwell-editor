import { createGenerator } from "unocss";
import { expect, it } from "vitest";
import config from "../uno.config.ts";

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
