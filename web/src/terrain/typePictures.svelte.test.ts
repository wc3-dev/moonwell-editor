// @vitest-environment jsdom
import { beforeEach, expect, it, vi } from "vitest";
import { connect } from "../bridge/index.ts";
import { answered, FakeCore, mapAt } from "../bridge/testing.ts";
import { footman } from "../mapView/testing.ts";
import { TypePictures } from "./typePictures.svelte.ts";

const drawn = vi.hoisted((): string[] => []);
vi.mock("../mapView/index.ts", async (original) => ({
  ...(await original<object>()),
  ModelPictures: class {
    async draw({ path }: { path: string }) {
      drawn.push(path);
      return `picture of ${path}`;
    }
  },
}));

beforeEach(() => {
  drawn.length = 0;
});

function open() {
  const map = {
    id: 1,
    info: mapAt("C:\\Maps\\Sample"),
    state: { dirty: false, canUndo: false, canRedo: false, title: null, options: null, parts: {} },
  };
  connect(
    new FakeCore(({ args }) => {
      const { typeId } = args as { typeId: string };
      const model = { none: null, same: "tree.mdl" }[typeId] ?? `${typeId}.mdl`;
      return answered({ samples: typeId === "none" ? [] : [footman({ model })] });
    }),
  );
  return new TypePictures({ map });
}

it("draws the types that are wanted, a model that several have once", async () => {
  const pictures = open();
  const want = (typeId: string) => pictures.want("doodad", typeId, document.body);
  want("tree");
  want("same");
  want("none");
  const forget = want("bush");
  forget();
  want("rock");
  expect(pictures.get("doodad", "tree")).toBeUndefined();
  await vi.waitFor(() => expect(pictures.get("doodad", "rock")).toBe("picture of rock.mdl"));
  expect(drawn).toEqual(["tree.mdl", "rock.mdl"]);
  expect([pictures.get("doodad", "same"), pictures.get("doodad", "none")]).toEqual([
    "picture of tree.mdl",
    null,
  ]);
  expect(pictures.get("doodad", "bush")).toBeUndefined();
});

it("does not cache a failed load as no picture and retries when wanted again", async () => {
  let fail = true;
  const map = {
    id: 1,
    info: mapAt("C:\\Maps\\Sample"),
    state: { dirty: false, canUndo: false, canRedo: false, title: null, options: null, parts: {} },
  };
  connect(
    new FakeCore(() => {
      if (fail) throw new Error("transient failure");
      return answered({ samples: [footman({ model: "retry.mdl" })] });
    }),
  );
  const pictures = new TypePictures({ map });
  pictures.want("doodad", "retry", document.body);
  await new Promise((resolve) => setTimeout(resolve, 10));
  expect(pictures.get("doodad", "retry")).toBeUndefined();

  fail = false;
  pictures.want("doodad", "retry", document.body);
  await vi.waitFor(() => expect(pictures.get("doodad", "retry")).toBe("picture of retry.mdl"));
});
