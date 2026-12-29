/**
 * A screen of the terminal, in xterm.js, which VS Code's terminal draws with too. The page loads this file when the first one
 * opens.
 */
import "@xterm/xterm/css/xterm.css";
import { FitAddon } from "@xterm/addon-fit";
import { type ILinkHandler, type ITheme, Terminal } from "@xterm/xterm";
import { copyText } from "../controls/index.ts";
import { widths } from "./widths.ts";

/** A screen's width in characters and its height in lines. */
export type Size = { columns: number; rows: number };

export type Screen = {
  readonly size: Size;
  /** Whether the cursor is in it. */
  readonly focused: boolean;
  /** Takes the room its element has now; nothing while that does not show. */
  fit(): void;
  /**
   * Takes the build of Windows whose console prints to it. That of Windows 10 ends each row of a long line as a line, which
   * xterm.js puts right.
   */
  runsOn(windowsBuild: number): void;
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
const backend = "conpty";

/** The contrast that text has at least with what is behind it, also where it is selected: VS Code's terminal has the same. */
const leastContrast = 4.5;

/**
 * What programs print as a link (OSC 8) opens in the user's own browser, and says where it goes, as its words can say anything.
 * xterm.js hands over the addresses of web pages alone. The app's window opens none itself (its `PageView`).
 */
const linksIn = (element: HTMLElement): ILinkHandler => ({
  activate: (_, address) => void window.open(address, "_blank", "noopener"),
  hover: (_, address) => {
    element.title = address;
  },
  leave: () => element.removeAttribute("title"),
});

/**
 * The keys as xterm.js itself tells them, by the letters of a Latin keyboard. On a Russian one, whose keys write others, those are
 * the keys in the same places.
 */
const [keyC, keyV] = [67, 86];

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
    windowsPty: { backend },
    minimumContrastRatio: leastContrast,
    linkHandler: linksIn(element),
    // The widths of characters are among what xterm.js may still change.
    allowProposedApi: true,
  });
  terminal.unicode.register(widths);
  terminal.unicode.activeVersion = widths.version;
  const fitting = new FitAddon();
  terminal.loadAddon(fitting);
  terminal.open(element);
  fitting.fit();
  terminal.onData(ontype);
  terminal.onResize(({ cols, rows }) => onresize({ columns: cols, rows }));

  terminal.attachCustomKeyEventHandler((event) => {
    if (event.type !== "keydown" || !event.ctrlKey || event.altKey) return true;
    // Ctrl C copies what is selected, and stops what runs when nothing is, as in VS Code.
    if (event.keyCode === keyC && terminal.hasSelection()) {
      void copyText(terminal.getSelection());
      terminal.clearSelection();
      return false;
    }
    // The browser pastes, and xterm.js takes it from there. Not every shell has a key for it.
    return event.keyCode !== keyV;
  });

  return {
    get size() {
      return { columns: terminal.cols, rows: terminal.rows };
    },
    get focused() {
      return element.contains(document.activeElement);
    },
    fit: () => fitting.fit(),
    runsOn: (buildNumber) => {
      terminal.options.windowsPty = { backend, buildNumber };
    },
    write: (text) => terminal.write(text),
    focus: () => terminal.focus(),
    wear: (colors) => {
      terminal.options.theme = colors;
    },
    dispose: () => terminal.dispose(),
  };
}
