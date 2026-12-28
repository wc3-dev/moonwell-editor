/**
 * How many columns a character takes in the terminal. xterm.js has the widths of Unicode 6, from before emoji had two columns. The
 * shell and Windows' console count two, and what is shown would be a column further off after each. This goes by the browser's own
 * Unicode.
 */
import type { IUnicodeVersionProvider } from "@xterm/xterm";

/** What lies on the character before it: accents, and the signs that join or colour an emoji. */
const isOnTop = /^[\p{Mn}\p{Me}\p{Cf}\u1160-\u11ff]$/u;
/** East Asian writing with its signs, by its blocks, and what is an emoji without a sign that says so. A flag's letters are narrow. */
const isWide =
  /^(?:[\u1100-\u115f\u2329\u232a\u2e80-\u303e\u3040-\ua4cf\ua960-\ua97f\uac00-\ud7a3\uf900-\ufaff\ufe10-\ufe19\ufe30-\ufe6f\uff00-\uff60\uffe0-\uffe6\u{16fe0}-\u{18dff}\u{1aff0}-\u{1b2ff}\u{1f200}-\u{1f265}\u{20000}-\u{3fffd}]|(?![\u{1f1e6}-\u{1f1ff}])\p{Emoji_Presentation})$/u;

export function widthOf(codepoint: number): 0 | 1 | 2 {
  if (codepoint < 0x20 || (codepoint >= 0x7f && codepoint < 0xa0)) return 0;
  // Nearly all that is printed.
  if (codepoint < 0x300) return 1;
  const character = String.fromCodePoint(codepoint);
  if (isOnTop.test(character)) return 0;
  return isWide.test(character) ? 2 : 1;
}

/** The widths, as xterm.js takes them. */
export const widths: IUnicodeVersionProvider = {
  version: "browser",
  wcwidth: widthOf,
  // What xterm.js has of a character is a number: whether it joins the one before in the first bit, and its width in the next two.
  charProperties: (codepoint, before) => {
    const width = widthOf(codepoint);
    const joined = (before >> 1) & 3;
    return width === 0 && joined > 0 ? (joined << 1) | 1 : width << 1;
  },
};
