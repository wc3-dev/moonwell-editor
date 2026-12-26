/**
 * A screen of the terminal, in xterm.js, which VS Code's terminal draws with too. The page loads this file when the first one
 * opens.
 */
import "@xterm/xterm/css/xterm.css";
import { FitAddon } from "@xterm/addon-fit";
import { type ITheme, Terminal } from "@xterm/xterm";
import { copyText } from "../controls/index.ts";

/** A screen's width in characters and its height in lines. */
export type Size = { columns: number; rows: number };

export type Screen = {
  readonly size: Size;
  /** Whether the cursor is in it. */
  readonly focused: boolean;
  /** Takes the room its element has now; nothing while that does not show. */
  fit(): void;
  /** Shows what a shell prints, with its colour codes. */
  write(text: string): void;
  focus(): void;
  wear(colors: ITheme): void;
  dispose(): void;
};

type Options = {
  /** Takes what the user types. */
  ontype: (text: string) => void;
  /** Hears of another size. */
  onresize: (size: Size) => void;
};

const fontFamily = '"JetBrains Mono Variable", ui-monospace, monospace';
const fontSize = 12;

/**
 * What Windows' console does with a screen that grows, which xterm.js has to do too: the new lines are empty ones below. Without
 * it xterm.js brings older lines back, over which the console then writes its empty ones.
 */
const windowsPty = { backend: "conpty" } as const;

/** Opens a screen as large as its element. */
export async function openScreen(
  element: HTMLElement,
  { ontype, onresize }: Options,
): Promise<Screen> {
  // Its width says how many characters fit. Without it the next one in the list is used.
  await document.fonts.load(`${fontSize}px ${fontFamily}`).catch(() => {});
  const terminal = new Terminal({
    fontFamily,
    fontSize,
    cursorBlink: true,
    scrollback: 5000,
    windowsPty,
  });
  const fitting = new FitAddon();
  terminal.loadAddon(fitting);
  terminal.open(element);
  fitting.fit();
  terminal.onData(ontype);
  terminal.onResize(({ cols, rows }) => onresize({ columns: cols, rows }));

  terminal.attachCustomKeyEventHandler((event) => {
    if (event.type !== "keydown" || !event.ctrlKey || event.altKey) return true;
    const key = event.key.toLowerCase();
    // Ctrl C copies what is selected, and stops what runs when nothing is, as in VS Code.
    if (key === "c" && terminal.hasSelection()) {
      void copyText(terminal.getSelection());
      terminal.clearSelection();
      return false;
    }
    // The browser pastes, and xterm.js takes it from there. Not every shell has a key for it.
    return key !== "v";
  });

  return {
    get size() {
      return { columns: terminal.cols, rows: terminal.rows };
    },
    get focused() {
      return element.contains(document.activeElement);
    },
    fit: () => fitting.fit(),
    write: (text) => terminal.write(text),
    focus: () => terminal.focus(),
    wear: (colors) => {
      terminal.options.theme = colors;
    },
    dispose: () => terminal.dispose(),
  };
}
