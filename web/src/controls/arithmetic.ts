/**
 * What a calculation typed into a number's box gives (mdlsvensson, 2026-10-29): `10*2+5`, `(3+4)/2`. One that starts with `*` or
 * `/` works on the value the field has, so `*2` doubles it; a `+` or `-` in front is a number's sign. `x` and `×` are times,
 * and a comma is what it is in a plain number (`pointed`). Null for any other text, a plain number among them.
 */
export function calculate(text: string, current: number): number | null {
  const typed = text.trim();
  if (isNumber(typed) || !/[-+*/x×()]/.test(typed)) return null;
  const whole = /^[*/x×]/.test(typed) ? `${current}${typed}` : typed;
  return new Calculation(whole.replace(/[x×]/g, "*").replace(/[\d.,]+/g, pointed)).result();
}

/**
 * A plain number with a comma for its point, with the point, and any other text as it is. So is a number whose comma can be the one
 * after its thousands, such as `1,500`.
 */
export function pointed(text: string): string {
  const typed = text.trim();
  const isDecimal = /^[-+]?\d*,\d+$/.test(typed) && !/^[-+]?[1-9]\d{0,2},\d{3}$/.test(typed);
  return isDecimal ? typed.replace(",", ".") : text;
}

const isNumber = (text: string) => /^[-+]?(\d+\.?\d*|\.\d+)(e[-+]?\d+)?$/i.test(text);

/** Reads a calculation from left to right: sums of products of signed numbers and brackets. NaN for what is none. */
class Calculation {
  readonly #tokens: string[];
  #at = 0;

  constructor(text: string) {
    this.#tokens = text.match(/\d+\.?\d*|\.\d+|\S/g) ?? [];
  }

  result(): number | null {
    const value = this.#sum();
    return this.#at === this.#tokens.length && Number.isFinite(value) ? value : null;
  }

  #next(...wanted: string[]): string | undefined {
    const token = this.#tokens[this.#at];
    if (token === undefined || !wanted.includes(token)) return undefined;
    this.#at++;
    return token;
  }

  #sum(): number {
    let value = this.#product();
    for (;;) {
      const sign = this.#next("+", "-");
      if (!sign) return value;
      value += this.#product() * (sign === "-" ? -1 : 1);
    }
  }

  #product(): number {
    let value = this.#signed();
    for (;;) {
      const by = this.#next("*", "/");
      if (!by) return value;
      value = by === "*" ? value * this.#signed() : value / this.#signed();
    }
  }

  #signed(): number {
    const sign = this.#next("+", "-");
    if (sign) return this.#signed() * (sign === "-" ? -1 : 1);
    if (this.#next("(")) {
      const value = this.#sum();
      return this.#next(")") ? value : Number.NaN;
    }
    return Number(this.#tokens[this.#at++] ?? "nothing");
  }
}
