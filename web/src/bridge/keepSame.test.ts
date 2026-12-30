import { describe, expect, it } from "vitest";
import { keepSame } from "./keepSame.ts";

const unit = (life: string) => ({
  id: "hfoo",
  fields: [
    { id: "unam", value: "Footman", modes: null },
    { id: "uhpm", value: life, modes: { sd: { value: "1" } } },
  ],
});

describe("a new answer in place of an old one", () => {
  it("is the old one when nothing is another", () => {
    const old = unit("420");
    expect(keepSame(old, unit("420"))).toBe(old);
  });

  it("has the new values, and the old one's own parts for the rest", () => {
    const old = unit("420");
    const now = keepSame(old, unit("500"));
    expect(now).toEqual(unit("500"));
    expect(now).not.toBe(old);
    expect(now.fields[0]).toBe(old.fields[0]);
    expect(now.fields[1]).not.toBe(old.fields[1]);
    expect(now.fields[1]?.modes).toBe(old.fields[1]?.modes);
  });

  it("keeps the parts of a list that one put in, or taken out, moved", () => {
    const list = (...ids: string[]) => ids.map((id) => ({ id }));
    const old = list("a", "b", "c");
    const more = keepSame(old, list("a", "x", "b", "c"));
    expect(more).toEqual(list("a", "x", "b", "c"));
    expect([more[0] === old[0], more[2] === old[1], more[3] === old[2]]).toEqual([
      true,
      true,
      true,
    ]);
    const less = keepSame(old, list("b", "c"));
    expect(less).toEqual(list("b", "c"));
    expect(less[0]).toBe(old[1]);
  });

  it("is the new one where the two have another form", () => {
    const pairs: [unknown, unknown][] = [
      [null, unit("1")],
      [unit("1"), null],
      [{ a: 1, b: 2 }, { a: 1 }],
      [{ a: 1 }, { a: 1, b: undefined }],
      [[1], { 0: 1 }],
      ["1", 1],
      [[], [[]]],
    ];
    for (const [old, now] of pairs) {
      expect(keepSame(old, structuredClone(now)), JSON.stringify([old, now])).toEqual(now);
    }
  });
});
