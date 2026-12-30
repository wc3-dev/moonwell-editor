/**
 * The markup of the game's texts: `|cAARRGGBB` starts a colour and `|r` ends it, `|n` or a line break starts a new line, `||`
 * is a bar, and `<AHhb,Dur1>` is a placeholder, which the game fills in (placeholders.ts).
 */

/** A piece of a text. Its colour is as the markup has it, `aarrggbb`; null for none, which the game shows white. */
export type Piece =
  | { type: "text"; text: string; color: string | null }
  | { type: "placeholder"; code: string; color: string | null }
  | { type: "break" };

// Neither an id nor a key has a space or a bar: "<50% life, and >0 mana" is text.
const codes = /\|c([0-9a-f]{8})|\|r|\|n|\r\n?|\n|\|\||<[^,<>|\s]+,[^,<>|\s]+(?:,[%.])?>/gi;

/** The pieces of a text. For a place of a single line, such as a title that it is pasted into, a line break is a space. */
export function piecesOf(markup: string, oneLine = false): Piece[] {
  const pieces: Piece[] = [];
  let color: string | null = null;
  let at = 0;
  const add = (text: string) => {
    const last = pieces.at(-1);
    if (text === "") return;
    if (last?.type === "text" && last.color === color) last.text += text;
    else pieces.push({ type: "text", text, color });
  };
  for (const match of markup.matchAll(codes)) {
    const [code, started] = match;
    add(markup.slice(at, match.index));
    at = match.index + code.length;
    if (started) color = started.toLowerCase();
    else if (code.toLowerCase() === "|r") color = null;
    else if (code === "||") add("|");
    else if (code.startsWith("<")) pieces.push({ type: "placeholder", code, color });
    else if (oneLine) add(" ");
    else pieces.push({ type: "break" });
  }
  add(markup.slice(at));
  return pieces;
}

/** What starts a new line in a text: what does already, or `|n` as in the game's own. */
export function lineBreakOf(markup: string): string {
  return markup.includes("\n") && !/\|n/i.test(markup) ? "\n" : "|n";
}

/**
 * Pieces as markup. A colour goes on over a line break when what follows has it too, and a bar that would read as a code is
 * written twice.
 */
export function markupOf(pieces: readonly Piece[], lineBreak = "|n"): string {
  let markup = "";
  let open: string | null = null;
  const paint = (color: string | null) => {
    if (color !== open) markup += color === null ? "|r" : `|c${color}`;
    open = color;
  };
  for (const [at, piece] of pieces.entries()) {
    if (piece.type === "break") {
      const next = pieces.slice(at).find((piece) => piece.type !== "break");
      if (!next?.color) paint(null);
      markup += lineBreak;
      continue;
    }
    paint(piece.color);
    markup += piece.type === "text" ? piece.text.replace(/\|(?=[crn|]|$)/gi, "||") : piece.code;
  }
  paint(null);
  return markup;
}

/** A piece's colour as CSS has it. The game shows every text solid, whatever the first two digits are. */
export const cssColor = (color: string | null): string =>
  color ? `#${color.slice(2)}` : "#ffffff";

/** A `#rrggbb` as the markup has it. */
export const markupColor = (css: string): string => `ff${css.slice(1).toLowerCase()}`;
