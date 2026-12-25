// @vitest-environment jsdom
import type { Terminal } from "@xterm/xterm";
import { afterEach, expect, it, vi } from "vitest";
import { openScreen } from "./xterm.ts";

const made = vi.hoisted(() => ({ terminals: [] as Terminal[] }));

vi.mock("@xterm/xterm", async (original) => {
  const { Terminal: Real } = await original<typeof import("@xterm/xterm")>();
  return {
    Terminal: class extends Real {
      constructor(...options: ConstructorParameters<typeof Real>) {
        super(...options);
        made.terminals.push(this);
      }
    },
  };
});

afterEach(() => vi.unstubAllGlobals());

it("keeps its lines when it grows, with the empty ones below, as Windows' console has them", async () => {
  vi.stubGlobal("matchMedia", () => ({
    addEventListener() {},
    removeEventListener() {},
    addListener() {},
    removeListener() {},
  }));
  Object.assign(document, { fonts: { load: async () => [] } });
  const element = document.body.appendChild(document.createElement("div"));
  const screen = await openScreen(element, { ontype: () => {}, onresize: () => {} });
  const [terminal] = made.terminals;
  if (!terminal) throw new Error("No terminal.");
  terminal.resize(20, 3);
  await new Promise<void>((done) => {
    terminal.write(["1", "2", "3", "4", "5"].join("\r\n"), done);
  });

  terminal.resize(20, 6);

  const { active } = terminal.buffer;
  const lines = Array.from({ length: active.length }, (_, at) =>
    active.getLine(at)?.translateToString(true),
  );
  expect(lines).toEqual(["1", "2", "3", "4", "5", "", "", ""]);
  expect(active.baseY).toBe(2);
  screen.dispose();
});
