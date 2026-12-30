// @vitest-environment jsdom
import { beforeEach, expect, it } from "vitest";
import { answered, type FakeCore } from "../bridge/testing.ts";
import { currentTheme, themeVariables } from "../settings/index.ts";
import { themeFileText, useFolder } from "../settings/testing.ts";
import { wear } from "./appearance.ts";
import { Frame } from "./frame.svelte.ts";
import { aCore, askedOf } from "./testing.ts";

let core: FakeCore;
let frame: Frame;

beforeEach(async () => {
  ({ core } = aCore({
    "window.state": () => answered({ maximized: false }),
    "window.colors": () => answered(),
  }));
  useFolder();
  frame = new Frame(async () => true);
  await frame.start();
});

const kept = () => askedOf(core, "settings.keep") as { key: string; value: { id: string } }[];

it("puts the theme on the page and on the window", () => {
  useFolder({ settings: '{"appearance.theme": "nord"}' });
  const { colors } = currentTheme();
  wear(currentTheme(), frame);

  const { style, dataset } = document.documentElement;
  expect(style.getPropertyValue("--background-base")).toBe(colors["background.base"]);
  expect(dataset.scheme).toBe("dark");
  expect(askedOf(core, "window.colors")).toEqual([
    { gutter: colors["background.gutter"], border: colors["border.normal"] },
  ]);
});

it("keeps the theme for the next start, and again only when it is another", () => {
  const theme = currentTheme();
  wear(theme, frame);
  wear(theme, frame);
  expect(kept()).toEqual([
    { key: "lastTheme", value: { id: theme.id, scheme: "dark", vars: themeVariables(theme) } },
  ]);

  const themes = { mine: themeFileText("Mine", "#303030") };
  useFolder({ settings: '{"appearance.theme": "mine"}', themes });
  wear(currentTheme(), frame);
  expect(kept().map(({ value }) => value.id)).toEqual([theme.id, "mine"]);
});

it("does not keep one that was kept at the last start", () => {
  const { id, type } = currentTheme();
  const lastTheme = { id, scheme: type, vars: themeVariables(currentTheme()) };
  useFolder({ state: JSON.stringify({ lastTheme }) });
  wear(currentTheme(), frame);
  expect(kept()).toEqual([]);
});
