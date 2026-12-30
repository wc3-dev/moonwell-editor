import { describe, expect, it } from "vitest";
import { toBytes, toText } from "./base64.ts";

describe("base 64", () => {
  it("is what Node makes of the same bytes, and gives them back", () => {
    const bytes = Uint8Array.from({ length: 300 }, (_, at) => at % 256);
    const text = Buffer.from(bytes).toString("base64");
    expect(toText(bytes)).toBe(text);
    expect(new Uint8Array(toBytes(text))).toEqual(bytes);
  });
});
