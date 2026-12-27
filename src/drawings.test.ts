// @vitest-environment jsdom
import { cleanup, render } from "@testing-library/svelte";
import { afterEach, describe, expect, it } from "vitest";
import { drawingOf, editorIcons, kindIcons, mapIcons } from "./controls/index.ts";
import { currentTheme, themeVariables } from "./settings/index.ts";

afterEach(cleanup);

const files = import.meta.glob<string>("./controls/drawings/*.svg", {
  query: "?raw",
  import: "default",
  eager: true,
});
const variables = Object.keys(themeVariables(currentTheme())).map((name) => `var(${name})`);

describe("a drawing", () => {
  it.each(Object.entries(files))("is 16 wide, in the theme's colours only: %s", (_, svg) => {
    const root = new DOMParser().parseFromString(svg, "image/svg+xml").documentElement;
    expect(root.getAttribute("viewBox")).toBe("0 0 16 16");
    expect(variables).toContain(root.getAttribute("color"));
    for (const part of [root, ...root.querySelectorAll("*")]) {
      expect([null, "none", "currentColor"]).toContain(part.getAttribute("fill"));
      expect([null, "none", "currentColor"]).toContain(part.getAttribute("stroke"));
      expect([null, ...variables]).toContain(part.getAttribute("color"));
      expect(part.getAttribute("style")).toBeNull();
    }
  });

  it("is found by the path of the game's picture, in upper or lower case", () => {
    const unit = files["./controls/drawings/Actions-Unit.svg"];
    expect(unit).toBeDefined();
    expect(drawingOf("ReplaceableTextures\\WorldEditUI\\Actions-Unit.blp")).toBe(unit);
    expect(drawingOf("replaceabletextures/worldeditui/actions-unit.blp")).toBe(unit);
    expect(drawingOf("ReplaceableTextures\\WorldEditUI\\Actions-New.blp")).toBeUndefined();
    expect(drawingOf("")).toBeUndefined();
  });

  it.each(Object.entries({ ...editorIcons, ...kindIcons, ...mapIcons }))(
    "is an icon as large as asked: %s",
    (_, icon) => {
      const { container } = render(icon, { size: 12 });
      const drawing = container.querySelector("svg")?.parentElement;
      expect(drawing?.style.width).toBe("12px");
      expect(drawing?.style.height).toBe("12px");
    },
  );
});
