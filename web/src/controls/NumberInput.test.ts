// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/svelte";
import { afterEach, expect, it, vi } from "vitest";
import NumberInput from "./NumberInput.svelte";

afterEach(cleanup);

it.each([true, false])(
  "marks a number whose comma can be the one after its thousands, and sends none",
  async (whole) => {
    const onset = vi.fn();
    render(NumberInput, { label: "Gold", value: 100, onset, whole });
    const box = screen.getByRole("textbox", { name: "Gold" });
    const type = async (value: string) => {
      await fireEvent.input(box, { target: { value } });
      await fireEvent.keyDown(box, { key: "Enter" });
    };
    await type("12,500");
    await type("1,500*2");
    expect(onset).not.toHaveBeenCalled();
    expect(box.ariaInvalid).toBe("true");
    await type("12,25");
    expect(onset.mock.calls).toEqual([[whole ? 12 : 12.25]]);
  },
);

it("marks nothing any more once it is emptied", async () => {
  const onset = vi.fn();
  render(NumberInput, { label: "Gold", value: 100, onset });
  const box = screen.getByRole<HTMLInputElement>("textbox", { name: "Gold" });
  for (const value of ["abc", ""]) {
    await fireEvent.input(box, { target: { value } });
    await fireEvent.blur(box);
  }
  await vi.waitFor(() => expect(box.value).toBe("100"));
  expect(box.ariaInvalid).toBe("false");
  expect(onset).not.toHaveBeenCalled();
});

it("sends what is typed while another number is on its way, and goes on from that", async () => {
  const sent: number[] = [];
  const answers: (() => void)[] = [];
  const onset = (value: number) => {
    sent.push(value);
    return new Promise<void>((done) => answers.push(done));
  };
  const { rerender } = render(NumberInput, { label: "Gold", value: 5, onset });
  const box = screen.getByRole<HTMLInputElement>("textbox", { name: "Gold" });
  const type = async (value: string) => {
    await fireEvent.input(box, { target: { value } });
    await fireEvent.keyDown(box, { key: "Enter" });
  };
  const answerAll = async () => {
    for (const [at, value] of sent.entries()) {
      await rerender({ value });
      answers[at]?.();
    }
    await new Promise((done) => setTimeout(done));
  };
  await type("6");
  await type("5.0");
  expect(sent).toEqual([6, 5]);
  await answerAll();
  expect(box.value).toBe("5");
  await type("5.0");
  expect(sent).toEqual([6, 5]);
  await type("*2");
  await type("*2");
  expect(sent).toEqual([6, 5, 10, 20]);
});
