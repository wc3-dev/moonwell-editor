// @vitest-environment jsdom
import { describe, expect, it } from "vitest";
import { levelWidths } from "./measure.ts";
import type { Row } from "./rows.ts";
import { fieldOf } from "./testing.ts";
import { type Editor, realText } from "./values.ts";

const rowOf = (id: string, values: string[], more = {}): Row => ({
  id,
  label: id,
  items: values.map((value, at) => fieldOf({ id, level: at + 1, value, ...more })),
  levels: true,
});
const values = (editor: Editor) => ({
  editorOf: () => editor,
  textOf: ({ value }: { value: string }) => realText(value),
});

describe("the columns of the levels", () => {
  it("are as wide as the numbers in them, with room to put back one that is changed", () => {
    const damage = ["5", "1000000", "5"];
    const [short, long, last] = levelWidths([rowOf("Hbz2", damage)], 3, values("number"));
    expect(short).toBe(last);
    expect(long).toBeGreaterThan(short ?? 0);
    const changed = levelWidths([rowOf("Hbz2", damage, { changed: true })], 3, values("number"));
    expect(changed[1]).toBeGreaterThan(long ?? 0);
  });

  it("are wide only at the levels that have something in them", () => {
    const [none, one, beyond] = levelWidths([rowOf("abuf", ["", "BHbz"])], 3, values("objects"));
    expect(none).toBe(beyond);
    expect(one).toBeGreaterThan(none ?? 0);
  });
});
