// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/svelte";
import { flushSync } from "svelte";
import { afterEach, beforeEach, expect, it } from "vitest";
import { connect, type NewValue, type ObjectView } from "../bridge/index.ts";
import { answered, FakeCore } from "../bridge/testing.ts";
import { fieldOf, unitOf } from "../fields/testing.ts";
import { useFolder } from "../settings/testing.ts";
import { layOutText, paste, selectAll } from "../tooltips/testing.ts";
import type { ObjectEditor } from "./editor.svelte.ts";
import ObjectsStage from "./ObjectsStage.svelte";

beforeEach(() => {
  layOutText();
  useFolder();
  connect(new FakeCore(() => answered()));
});
afterEach(cleanup);

const footman = unitOf([fieldOf({ id: "utip", label: "Tooltip", type: "string", value: "Old" })], {
  id: "h000",
});

it("the tooltip editor sends to the object it was opened for, whichever shows by then", async () => {
  const sent: [string, NewValue[]][] = [];
  const dialog = { tooltip: { kind: "unit", id: "h000" } };
  let shown = $state.raw<ObjectView | null>(null);
  const editor = {
    actions: { dialog, closeDialog: () => {} },
    problem: "",
    get object() {
      return shown;
    },
    level: 1,
    seen: (_: string, id: string) => (id === "h000" ? footman : null),
    setOf: async ({ id }: { id: string }, values: NewValue[]) => {
      sent.push([id, values]);
      return null;
    },
  } as unknown as ObjectEditor;
  render(ObjectsStage, { editor });
  const box = () => screen.getByRole("textbox", { name: "Tooltip" });
  await selectAll(box());
  await paste(box(), "New");
  shown = null;
  flushSync();
  expect(box().textContent).toBe("New");
  await new Promise((resolve) => setTimeout(resolve, 450));
  expect(sent).toEqual([["h000", [{ field: "utip", level: 0, value: "New" }]]]);
});
