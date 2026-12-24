import { describe, expect, it } from "vitest";
import { calculate } from "./arithmetic.ts";

const results = (texts: string[], current = 0) => texts.map((text) => calculate(text, current));

describe("a calculation", () => {
  it("gives its result, products before sums and brackets first", () => {
    const texts = ["10*2+5", "10+2*5", "(3+4)/2", "100 - 15 - 5", "8/2/2", "3 x 4", "3×4", "1,5*2"];
    expect(results(texts)).toEqual([25, 20, 3.5, 80, 2, 12, 12, 3]);
  });

  it("reads a sign as the number's", () => {
    expect(results(["2*-3", "-2*3", "5--1", "+5+1"])).toEqual([-6, -6, 6, 6]);
  });

  it("works on the value there is when it starts with * or /", () => {
    expect(results(["*2", "/4", "x2"], 420)).toEqual([840, 105, 840]);
  });

  it("is no plain number, whatever its form", () => {
    expect(results(["-5", "+5", "1.5", "1e-5", "2.5E+3", ".25"])).toEqual(Array(6).fill(null));
  });

  it("is no other text, nor a division by 0", () => {
    const texts = ["ten", "abc", "", "5+", "(5", "5)", "5/0", "2 3*4", "()", "*", "1,5"];
    expect(results(texts)).toEqual(Array(texts.length).fill(null));
  });
});
