// @vitest-environment jsdom
import { render, screen } from "@testing-library/svelte";
import { createRawSnippet } from "svelte";
import { expect, it } from "vitest";
import Section from "./Section.svelte";

it("has the whole title at hand where there is no room for it", () => {
  const children = createRawSnippet(() => ({ render: () => "<p>Values</p>" }));
  const title = "Footmen and Knights with two Priests for the second attack";
  render(Section, { title, note: "Used by 2 lines", children });
  expect(screen.getByTitle(title).className).toContain("truncate");
});
