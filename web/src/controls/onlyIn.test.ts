import { expect, it } from "vitest";
import { onlyIn } from "./onlyIn.ts";

it("marks what Classic does not have by the graphics that do", () => {
  expect(onlyIn(["sd", "hd", "de"])).toBeUndefined();
  expect(onlyIn(["hd", "de"])).toBe("HD");
  expect(onlyIn(["hd"])).toBe("RE");
  expect(onlyIn(["de"])).toBe("DE");
});
