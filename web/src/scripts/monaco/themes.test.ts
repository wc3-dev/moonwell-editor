import { expect, it } from "vitest";
import { codeThemes, loadCodeThemes } from "../../settings/index.ts";
import { themeExtension } from "./themes.ts";

it("the extension has every code theme, light or dark, each with its own file as it is", async () => {
  const { contributes, files } = await themeExtension();
  expect(contributes.map(({ label }) => label)).toEqual(codeThemes.map(({ name }) => name));
  expect(files.size).toBe(codeThemes.length);
  for (const [at, { id, file, type }] of (await loadCodeThemes()).entries()) {
    const { path = "", uiTheme } = contributes[at] ?? {};
    expect(files.get(path.replace("./", "/"))).toBe(file);
    if (!id.endsWith("high-contrast")) expect(uiTheme).toBe(type === "dark" ? "vs-dark" : "vs");
  }
  const strong = contributes.filter(({ uiTheme }) => uiTheme.startsWith("hc-"));
  expect(strong.map(({ label, uiTheme }) => [label, uiTheme])).toEqual([
    ["GitHub Dark High Contrast", "hc-black"],
    ["GitHub Light High Contrast", "hc-light"],
  ]);
});
