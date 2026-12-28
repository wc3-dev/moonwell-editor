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
