import { expect, it } from "vitest";
import { allMade, inTurn } from "./inTurn.ts";

it("makes one edit after the other, and the first at once", async () => {
  const done: string[] = [];
  let answer = () => {};
  const first = inTurn(async (waited) => {
    done.push(`first ${waited}`);
    await new Promise<void>((resolve) => {
      answer = resolve;
    });
  });
  const second = inTurn(async (waited) => {
    done.push(`second ${waited}`);
    return 2;
  });
  const all = allMade()?.then(() => done.push("all"));
  expect(done).toEqual(["first false"]);
  answer();
  expect(await second).toBe(2);
  await Promise.all([first, all]);
  expect(done).toEqual(["first false", "second true", "all"]);
  expect(allMade()).toBeNull();
  await inTurn(async (waited) => done.push(`third ${waited}`));
  expect(done.at(-1)).toBe("third false");
});

it("goes on after an edit that failed, which its own caller hears of", async () => {
  const failed = inTurn(() => Promise.reject(new Error("no")));
  const next = inTurn(async () => "next");
  await expect(failed).rejects.toThrow("no");
  expect(await next).toBe("next");
});
