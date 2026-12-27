/**
 * The values that a `/` lists in a text (mdlsvensson, 2026-10-29). The words after it narrow the list. A number at their end
 * picks the level, and a `.` or `%` how the number shows: `/dur2`, `/dataa%`. The id of an object lists the values of that one.
 */
import { codeOf, formsFor, type NumberForm, shownAs } from "./placeholders.ts";
import { numberAt, type Source } from "./source.ts";

export type Suggestion = {
  /** The placeholder it puts in. */
  code: string;
  name: string;
  /** The name of the object it is a value of; "" for the text's own. */
  owner: string;
  /** What the game shows for it; undefined when that is not known. */
  shown: string | undefined;
};

const most = 40;

/** What stands for a placeholder in the text before the cursor. */
export const inPlace = "\uFFFC";

/** What is typed after a `/` that starts a word, up to the cursor; null when there is none. */
export function askedAfterSlash(before: string): string | null {
  const [, asked] = /(?:^|[\s\uFFFC])\/([\p{L}\p{N}%.]*)$/u.exec(before) ?? [];
  return asked ?? null;
}

/** The values that what was typed asks for, those of the first source first. A level it does not say is the one given. */
export function suggest(sources: readonly Source[], asked: string, level: number): Suggestion[] {
  // An id can end in digits, which are no level then.
  const named = sources.find(({ ids: [id = ""] }) => isOf(id, asked));
  const rest = named ? asked.slice(named.ids[0]?.length) : asked;
  const [, words = "", digits, form] = /^(.*?)(\d*)([%.]?)$/.exec(rest) ?? [];
  const wanted = words.toLowerCase();
  const all = (named ? [named] : sources).flatMap((source): Suggestion[] => {
    const [id = ""] = source.ids;
    const at = Math.min(Math.max(1, Number(digits || level)), Math.max(1, source.levels));
    return source.values.flatMap(({ key, name, leveled }) => {
      const named = `${key} ${name} ${id} ${source.name}`.toLowerCase();
      if (!named.includes(wanted)) return [];
      const own = leveled ? at : 0;
      const number = numberAt(source, key, own);
      const forms = form ? [form as NumberForm] : formsFor(number);
      return forms.map((form) => ({
        code: codeOf({ id, key, level: own, form }),
        name,
        owner: source.name,
        shown: number === undefined ? undefined : shownAs(number, form),
      }));
    });
  });
  return all.slice(0, most);
}

/** Whether what was typed is an id, with nothing after it but a level and a form. */
function isOf(id: string, asked: string): boolean {
  const start = asked.slice(0, id.length).toLowerCase();
  return id !== "" && start === id.toLowerCase() && /^\d*[%.]?$/.test(asked.slice(id.length));
}
