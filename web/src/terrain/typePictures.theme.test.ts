// @vitest-environment jsdom
import { expect, it, vi } from "vitest";
import { connect } from "../bridge/index.ts";
import { answered, FakeCore, mapAt } from "../bridge/testing.ts";
import { footman } from "../mapView/testing.ts";
import { currentTheme } from "../settings/index.ts";
import { themeFileText, useFolder } from "../settings/testing.ts";
import { TypePictures } from "./typePictures.svelte.ts";

vi.mock("../mapView/index.ts", async (original) => ({
  ...(await original<object>()),
  ModelPictures: class {
    draw = async (_: object, size: number, behind: number[]) =>
      `${size} pixels on ${behind.map((part) => Math.round(part * 255))}`;
  },
}));

const place = document.body.appendChild(document.createElement("span"));

function open() {
  connect(new FakeCore(() => answered({ samples: [footman({ model: "Tree.mdl" })] })));
  const state = {
    dirty: false,
    canUndo: false,
    canRedo: false,
    title: null,
    options: null,
    parts: {},
  };
  const pictures = new TypePictures({ map: { id: 1, info: mapAt("C:\\Maps\\Sample"), state } });
  /** The picture some time after its place has come into view. */
  return async () => {
    // As the class `bg-field` of the place does it.
    place.style.backgroundColor = currentTheme().colors["background.field"];
    pictures.want("doodad", "tree", place);
    await new Promise((done) => setTimeout(done, 100));
    return pictures.get("doodad", "tree");
  };
}

it("a picture stands on the theme's colour as it is now", async () => {
  /** The user's own theme, with this colour in its file. */
  const wear = (base: string) =>
    useFolder({
      settings: '{"appearance.theme": "mine"}',
      themes: { mine: themeFileText("Mine", base) },
    });
  wear("#101010");
  const picture = open();
  expect(await picture()).toBe("56 pixels on 11,11,11");
  wear("#f0f0f0");
  expect(await picture()).toBe("56 pixels on 168,168,168");
});
