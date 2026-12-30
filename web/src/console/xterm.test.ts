// @vitest-environment jsdom
import type { Terminal } from "@xterm/xterm";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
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

beforeEach(() => {
  vi.stubGlobal("matchMedia", () => ({
    addEventListener() {},
    removeEventListener() {},
    addListener() {},
    removeListener() {},
  }));
  Object.assign(document, { fonts: { load: async () => [] } });
});
afterEach(() => vi.unstubAllGlobals());

/** A screen, with xterm.js's own terminal and what is typed in it. */
async function open() {
  const element = document.body.appendChild(document.createElement("div"));
  const typed: string[] = [];
  const ontype = (text: string) => void typed.push(text);
  const screen = await openScreen(element, { ontype, onresize: () => {} });
  const terminal = made.terminals.at(-1) as Terminal;
  const print = (text: string) => new Promise<void>((done) => terminal.write(text, done));
  return { element, screen, terminal, typed, print };
}

it("keeps its lines when it grows, with the empty ones below, as Windows' console has them", async () => {
  const { screen, terminal, print } = await open();
  terminal.resize(20, 3);
  await print(["1", "2", "3", "4", "5"].join("\r\n"));

  terminal.resize(20, 6);

  const { active } = terminal.buffer;
  const lines = Array.from({ length: active.length }, (_, at) =>
    active.getLine(at)?.translateToString(true),
  );
  expect(lines).toEqual(["1", "2", "3", "4", "5", "", "", ""]);
  expect(active.baseY).toBe(2);
  screen.dispose();
});

it("has a line that goes over several rows as one, also where the console of Windows 10 ends each", async () => {
  const rows = async (build: number) => {
    const { screen, terminal, print } = await open();
    terminal.resize(20, 5);
    screen.runsOn(build);
    await print(`${"a".repeat(20)}\r\n${"b".repeat(10)}\r\nend\r\n`);
    terminal.resize(12, 5);
    const { active } = terminal.buffer;
    return Array.from({ length: 3 }, (_, at) => {
      const line = active.getLine(at);
      return `${line?.isWrapped ? "~" : ""}${line?.translateToString(true)}`;
    });
  };
  expect(await rows(19045)).toEqual(["a".repeat(20), `~${"b".repeat(10)}`, "end"]);
  expect(await rows(22631)).toEqual(["a".repeat(12), `~${"a".repeat(8)}`, "b".repeat(10)]);
});

it.each([
  ["v", "c"],
  ["м", "с"], // Russian
  ["ω", "ψ"], // Greek
])("pastes with the V key and copies with the C key, whose letters are %s and %s", async (v, c) => {
  const writeText = vi.fn(async () => {});
  vi.stubGlobal("navigator", Object.assign(Object.create(navigator), { clipboard: { writeText } }));
  const { terminal, typed, print } = await open();
  await print("built");
  terminal.select(0, 0, 5);
  const press = (key: string, code: string, keyCode: number) =>
    terminal.textarea?.dispatchEvent(
      new KeyboardEvent("keydown", { key, code, keyCode, ctrlKey: true, cancelable: true }),
    );
  press(c, "KeyC", 67);
  const pastes = press(v, "KeyV", 86); // The browser pastes when nobody prevents it.
  expect({ copied: writeText.mock.calls, pastes, typed }).toEqual({
    copied: [["built"]],
    pastes: true,
    typed: [],
  });
  press(c, "KeyC", 67);
  expect(typed).toEqual(["\x03"]);
});

it("moves text that cannot be read on what is behind it, as VS Code's terminal does", async () => {
  const { terminal } = await open();
  expect(terminal.options.minimumContrastRatio).toBe(4.5);
});

it("opens a link in another window without a question, and says where it goes", async () => {
  const opens = vi.fn();
  vi.stubGlobal("open", opens);
  const { element, terminal } = await open();
  const { linkHandler } = terminal.options;
  const range = { start: { x: 1, y: 1 }, end: { x: 8, y: 1 } };
  const at = new MouseEvent("click");
  linkHandler?.hover?.(at, "https://example.com/docs", range);
  expect(element.title).toBe("https://example.com/docs");
  linkHandler?.leave?.(at, "https://example.com/docs", range);
  expect(element.title).toBe("");
  linkHandler?.activate(at, "https://example.com/docs", range);
  expect(opens.mock.calls).toEqual([["https://example.com/docs", "_blank", "noopener"]]);
  // Only web pages: xterm.js leaves out all others.
  expect(linkHandler?.allowNonHttpProtocols).toBeFalsy();
});

it.each([
  ["🚀✅❌✨⚡", 10],
  ["漢字かな한글，", 14],
  ["é–│█►", 5],
  ["e\u0301👍🏽", 5], // An accent of its own, and a hand with a colour: the shell has the two apart.
  ["❤\ufe0f", 1], // No emoji without the sign after it.
  ["🇸🇪", 2],
])("gives the characters of %s the columns that the shell counts", async (text, columns) => {
  const { terminal, print } = await open();
  await print(text);
  expect(terminal.buffer.active.cursorX).toBe(columns);
  expect(terminal.buffer.active.getLine(0)?.translateToString(true)).toBe(text);
});
