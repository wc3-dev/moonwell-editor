// @vitest-environment jsdom
import { beforeEach, expect, it, vi } from "vitest";
import { connect } from "../bridge/index.ts";
import { answered, FakeCore, mapAt } from "../bridge/testing.ts";
import { footman } from "../mapView/testing.ts";
import { settings } from "../settings/index.ts";
import { useFolder } from "../settings/testing.ts";
import { TypePictures } from "./typePictures.svelte.ts";

const waiting = vi.hoisted((): (() => void)[] => []);
vi.mock("../mapView/index.ts", async (original) => ({
  ...(await original<object>()),
  ModelPictures: class {
    async draw({ path, mode }: { path: string; mode: string }, _: number, behind: number[]) {
      await new Promise<void>((done) => waiting.push(done));
      return `${path} in ${mode} on ${behind.map((part) => Math.round(part * 255))}`;
    }
  },
}));

let asked = () => {};
let place: HTMLElement;
beforeEach(() => {
  useFolder();
  asked = () => {};
  place = document.createElement("span");
  place.style.backgroundColor = "rgb(239, 241, 243)";
  document.body.append(place);
  // As a browser's: what is not in the page has no style.
  const styleOf = getComputedStyle;
  vi.stubGlobal("getComputedStyle", (element: Element) =>
    element.isConnected ? styleOf(element) : { backgroundColor: "" },
  );
});

function open() {
  const model = (args: unknown) => `${(args as { typeId: string }).typeId}.mdl`;
  const core = new FakeCore(({ command, args }) => {
    asked();
    if (command === "settings.write") return answered();
    return answered({ samples: [footman({ model: model(args) })] });
  });
  connect(core);
  const state = {
    dirty: false,
    canUndo: false,
    canRedo: false,
    title: null,
    options: null,
    parts: {},
  };
  return new TypePictures({ map: { id: 1, info: mapAt("C:\\Maps\\Sample"), state } });
}
/** Lets the picture whose turn it is be drawn, and gives the next one time to come. */
const draw = async () => {
  await vi.waitFor(() => expect(waiting).toHaveLength(1));
  waiting.shift()?.();
};

it("a picture that waited is of the graphics mode that it was wanted in", async () => {
  const pictures = open();
  for (const typeId of ["Tree", "Bush"]) pictures.want("doodad", typeId, place);
  await vi.waitFor(() => expect(waiting).toHaveLength(1));
  settings.graphicsMode = "sd";
  await draw();
  await draw();
  settings.graphicsMode = "de";
  await vi.waitFor(() => expect(pictures.get("doodad", "Bush")).toBeDefined());
  expect(pictures.get("doodad", "Bush")).toBe("Bush.mdl in de on 239,241,243");
});

it("a picture stands on the colour of its place, also when that left the page for a while", async () => {
  const pictures = open();
  const forget = pictures.want("doodad", "Tree", place);
  // The user types in the filter while the core is asked for the model, and the row goes.
  asked = () => {
    place.remove();
    forget();
  };
  await draw();
  await vi.waitFor(() => expect(pictures.get("doodad", "Tree")).toBeDefined());
  expect(pictures.get("doodad", "Tree")).toBe("Tree.mdl in de on 239,241,243");
});
