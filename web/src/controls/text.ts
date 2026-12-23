/**
 * The page's texts (mdlsvensson, 2026-10-27): every label, tooltip, notice and error the page writes is in `strings.json`, by a
 * key named for where it shows (`tree.standard`, `status.problems`). A `{name}` in a text is filled from the values given.
 * A count's text is two keys, `.one` for 1 and `.other` for any other count.
 */
import strings from "./strings.json";

/** A key of the page's text; a key not in the file is a compile error. */
export type TextKey = Exclude<keyof typeof strings, "_about">;

/** The text of `key`, its `{name}` placeholders filled from `values`; a placeholder with no value stays as written. */
export function t(key: TextKey, values?: Record<string, string | number>): string {
  const text: string = strings[key];
  if (!values) return text;
  return text.replace(/\{(\w+)\}/g, (whole, name: string) =>
    name in values ? String(values[name]) : whole,
  );
}

/** The text for a count: `key.one` for 1, `key.other` for any other, with `{count}` filled. */
export function tCount(
  key: TextKey extends infer K ? (K extends `${infer Base}.one` ? Base : never) : never,
  count: number,
  values?: Record<string, string | number>,
): string {
  return t(`${key}.${count === 1 ? "one" : "other"}` as TextKey, { count, ...values });
}
