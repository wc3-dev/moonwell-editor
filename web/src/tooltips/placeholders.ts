/**
 * A placeholder names a value of an object in a text, and the game fills it in: `<AHhb,Dur2>` is how long the ability AHhb
 * lasts at level 2. The game matches the id's case, and not the key's (game facts, 2026-10-29).
 */

/** How the number shows: whole, with one decimal (`.`), or a hundred times as high (`%`), for a text with a % sign after it. */
export type NumberForm = "" | "." | "%";

export type Placeholder = {
  id: string;
  /** What the game calls the value, such as `Dur`. One that ends in a number (`mindmg1`) is read as a key and a level. */
  key: string;
  /** 0 for none. */
  level: number;
  form: NumberForm;
};

/** What a placeholder says; null for any other text. */
export function placeholderOf(code: string): Placeholder | null {
  const [, id, key, level, form = ""] =
    /^<([^,<>]+),([^,<>]+?)(\d*)(?:,([%.]))?>$/.exec(code) ?? [];
  if (id === undefined || key === undefined) return null;
  return { id: id.trim(), key: key.trim(), level: Number(level), form: form as NumberForm };
}

/** A placeholder as a text has it. */
export function codeOf({ id, key, level, form }: Placeholder): string {
  return `<${id},${keyAt(key, level)}${form && `,${form}`}>`;
}

/** The key of a value at a level, `Dur2`. */
export const keyAt = (key: string, level: number): string => (level > 0 ? `${key}${level}` : key);

/**
 * A value as the game shows it in a text (game facts, 2026-10-29): rounded down, so 0.33 shows 0 and 1.5 shows 1; with `.`
 * 0.125 shows 0.1 and 13 shows 13; with `%` 0.11 shows 11. How the last two round further on was not measured.
 */
export function shownAs(value: string, form: NumberForm = ""): string {
  if (!isNumber(value)) return value;
  // A hair more, for what a number holds just under: 0.11 × 100.
  const down = (number: number) => Math.floor(number + 1e-6);
  if (form === ".") return String(down(Number(value) * 10) / 10);
  return String(down(Number(value) * (form === "%" ? 100 : 1)));
}

/** The forms that show a value as it is: itself when it is whole, and else both others. */
export function formsFor(value: string | undefined): NumberForm[] {
  const whole = value === undefined || !isNumber(value) || Number.isInteger(Number(value));
  return whole ? [""] : [".", "%"];
}

const isNumber = (value: string): boolean => value.trim() !== "" && Number.isFinite(Number(value));
