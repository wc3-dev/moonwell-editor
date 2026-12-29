import { expect, it } from "vitest";
import { fieldOf, unitOf } from "../fields/testing.ts";
import { chipOf } from "./chips.ts";
import { sourceOf } from "./source.ts";

const footman = sourceOf(
  unitOf(
    [
      fieldOf({ id: "uhpm", value: "420" }),
      fieldOf({ id: "ua1b", value: "11" }),
      fieldOf({ id: "ua1d", value: "1" }),
    ],
    { id: "h000", baseId: "hfoo" },
  ),
);
const blizzard = sourceOf(
  unitOf([fieldOf({ id: "Hbz1", label: "Waves", data: 1, level: 1, value: "0.25" })], {
    kind: "ability",
    id: "AHbz",
    levels: 3,
  }),
  "Blizzard",
);
const label = (code: string, others = [blizzard]) => chipOf(code, footman, others).label;

it("a placeholder says what it stands for and what that is, in whichever case its key is", () => {
  expect(label("<h000,realhp>")).toBe("Hit Points = 420");
  expect(label("<h000,mindmg1>")).toBe("Damage - Lowest (Attack 1) = 12");
  expect(chipOf("<h000,realhp>", footman, []).title).toBe(
    "Hit Points, filled in by the game\n<h000,realhp>",
  );
});

it("another object's says whose it is, by its id until its name is known", () => {
  expect(label("<AHbz,DataA1,%>")).toBe("Blizzard: Waves 1 = 25");
  expect(label("<AHbz,DataA1,%>", [])).toBe("AHbz: DataA 1 ×100");
});

it("names the ability whose own id it has, and not one made from that", () => {
  const holyLight = (id: string, baseId: string | null, value: string) =>
    sourceOf(
      unitOf([fieldOf({ id: "Hhb1", label: "Healed", data: 1, level: 1, value })], {
        kind: "ability",
        id,
        baseId,
        levels: 3,
      }),
      "Holy Light",
    );
  const custom = holyLight("A000", "AHhb", "999");
  expect(label("<AHhb,DataA1>", [custom, holyLight("AHhb", null, "200")])).toBe(
    "Holy Light: Healed 1 = 200",
  );
  // The game shows that ability's own numbers.
  expect(label("<AHhb,DataA1>", [custom])).toBe("AHhb: DataA 1");
  expect(chipOf("<AHhb,DataA1>", custom, []).label).toBe("AHhb: DataA 1");
});

it("one with a value the object has not says what is written", () => {
  expect(label("<h000,Dur2>")).toBe("Dur 2");
  expect(chipOf("<broken", footman, [])).toEqual({ label: "<broken", title: "<broken" });
});
