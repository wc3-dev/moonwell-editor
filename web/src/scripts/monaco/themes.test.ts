import { expect, it } from "vitest";
import { codeThemes, loadCodeThemes } from "../../settings/index.ts";
import { themeExtension } from "./themes.ts";

it("the extension has every code theme, light or dark, each with its own file as it is", async () => {
  const { contributes, files } = await themeExtension();
  expect(contributes.map(({ label }) => label)).toEqual(codeThemes.map(({ name }) => name));
  expect(files.size).toBe(codeThemes.length);
  for (const [at, { file, type }] of (await loadCodeThemes()).entries()) {
    const { path = "", uiTheme } = contributes[at] ?? {};
    expect(files.get(path.replace("./", "/"))).toBe(file);
    expect(uiTheme).toBe(type === "dark" ? "vs-dark" : "vs");
  }
});
