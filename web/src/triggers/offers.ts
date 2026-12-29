/** What the list under an open value has: everything that the value can be, by the text typed. */
import type {
  FunctionChoice,
  GivenValue,
  ParameterChoices,
  ParameterView,
} from "../bridge/index.ts";
import { calculate, pointed, type TextKey, t } from "../controls/index.ts";
import { fullName, iconPath, type Listed } from "../lists/index.ts";

/** Where in the list something is; each has a heading. */
export type OfferGroup =
  | "now"
  | "typed"
  | "ready"
  | "region"
  | "preset"
  | "object"
  | "thing"
  | "variable"
  | "function"
  | "file"
  | "empty";

export const groupNames: Record<OfferGroup, TextKey> = {
  now: "triggers.value.now",
  typed: "triggers.value.typed",
  ready: "triggers.value.ready",
  region: "triggers.value.regions",
  preset: "triggers.value.presets",
  object: "triggers.value.objects",
  thing: "triggers.value.things",
  variable: "triggers.value.variables",
  function: "triggers.value.functions",
  file: "triggers.value.files",
  empty: "triggers.value.empty",
};

/** Something that a value can be. */
export type Offer = {
  key: string;
  group: OfferGroup;
  text: string;
  /** What stands small after it. */
  note?: string;
  /** The path of its icon. */
  icon?: string;
  /** Null for the value as it is. */
  value: GivenValue | null;
};

/** An offer with what else is said of it, which finds it but does not show. */
type Known = Offer & { words: string; weight: number };

/** How many of a group show while nothing is typed: the others are found by typing. */
const mostOfGroup = 60;
const mostFound = 120;

/** What a value says, without the parentheses that World Editor puts around a function. Any others are the text's or the name's own. */
export const bare = ({ kind, text }: Pick<ParameterView, "kind" | "text">): string =>
  kind === "function" && text.startsWith("(") && text.endsWith(")") ? text.slice(1, -1) : text;

export const typedValue = (value: string): GivenValue => ({ kind: "value", value, inside: null });

/** The words of a text, which is matched by them. */
export const wordsOf = (text: string): string[] =>
  text.toLowerCase().match(/[+-]?\d+(?:\.\d+)?(?![\p{L}\d])|[\p{L}\d]+/gu) ?? [];

/** How well a text has all of some words: 0 when it lacks one, more for words that begin or are the text's own, and 1 for none. */
export function matchOf(text: string, wanted: readonly string[]): number {
  const own = wordsOf(text);
  const whole = text.toLowerCase();
  let score = 1;
  for (const [index, word] of wanted.entries()) {
    const at = own.findIndex((each) => each.startsWith(word));
    if (at >= 0) score += 3 + (own[at] === word ? 1 : 0) + (at === index ? 1 : 0);
    else if (word.length > 2 && whole.includes(word)) score += 0.5;
    else return 0;
  }
  return wanted.length === 0 ? 1 : score / (1 + own.length * 0.06);
}

/** An object's id as the script has it, which can stand for a whole number: a skin is one. */
const quotedId = /^'[!-~]{4}'$/;

/**
 * What is typed for a value, as the core gets it: any text, or for a number one or a calculation, from the number that it is. A whole
 * one can be an id in single quotes. Null for what is only looked for.
 */
export function typedIn(
  { value, object, number }: ParameterChoices,
  text: string,
  now: string,
): string | null {
  if (!value || object) return null;
  if (!number) return text;
  if (number.whole && quotedId.test(text.trim())) return text.trim();
  const typed = pointed(text).trim();
  const result = calculate(typed, Number(now) || 0) ?? (typed === "" ? Number.NaN : Number(typed));
  if (!Number.isFinite(result)) return null;
  return String(number.whole ? Math.round(result) : Math.round(result * 1e6) / 1e6);
}

const given = (kind: GivenValue["kind"], value: string): GivenValue => ({
  kind,
  value,
  inside: null,
});

/** Everything that a value can be but for objects, in the order it is looked for. */
function knownOf(choices: ParameterChoices): Known[] {
  const { ready, presets, variables, functions, files } = choices;
  const own = new Set(
    ready.map(({ value: { kind, value, inside } }) => (inside ? "" : `${kind} ${value}`)),
  );
  const more = ({ value, text, reads, empty }: FunctionChoice): Known => {
    const [title = "", ...rest] = text.split(" - ").reverse();
    // A comparison has no words but its values, and all of them read the same.
    const hasWords = /[\p{L}\p{N}]/u.test(reads.replace(/\[[^\]]*\]/g, ""));
    return {
      key: `function ${value}`,
      group: empty ? "empty" : "function",
      text: hasWords ? reads : title,
      note: rest.reverse().join(" - "),
      words: `${reads} ${title}`,
      value: given("function", value),
      weight: empty ? 0.6 : 1,
    };
  };
  return [
    ...ready.map(
      ({ value, text, from, rare }, at): Known => ({
        key: `ready ${at}`,
        group: from === "region" ? "region" : "ready",
        text,
        words: text,
        value,
        weight: rare ? 0.9 : from === "region" ? 1.2 : 1.3,
      }),
    ),
    ...presets.map(
      ({ value, text }): Known => ({
        key: `preset ${value}`,
        group: "preset",
        text,
        words: text,
        value: given("preset", value),
        weight: 1.15,
      }),
    ),
    ...variables.map(
      ({ value, text }): Known => ({
        key: `variable ${value}`,
        // The script's names for what is on the map: a unit, a region, a sound.
        group: value.startsWith("gg_") && !value.startsWith("gg_trg_") ? "thing" : "variable",
        text,
        words: text,
        value: given("variable", value),
        weight: 1.1,
      }),
    ),
    ...functions.filter(({ value }) => !own.has(`function ${value}`)).map(more),
    ...files.map(
      (path): Known => ({
        key: `file ${path}`,
        group: "file",
        text: path,
        words: path,
        value: typedValue(path),
        weight: 1,
      }),
    ),
  ];
}

export const offerOfObject = ({ entry }: Listed): Offer => ({
  key: `object ${entry.id}`,
  group: "object",
  text: fullName(entry),
  note: entry.id,
  icon: iconPath(entry),
  value: typedValue(entry.id),
});

/** A text that is empty on purpose: one that holds nothing yet keeps the triggers out of the script. */
const emptyText: Offer = {
  key: "empty text",
  group: "typed",
  text: t("triggers.value.emptyText"),
  value: typedValue(""),
};

/** The offers that show, and how many more there are of a group than do. */
export type Offers = { offers: Offer[]; more: Partial<Record<OfferGroup, number>> };

/**
 * What the list has for a text. Without one it is everything by its group, the value as it is first, so that Enter changes nothing. For
 * a text it is what matches, the best first.
 * @param objects Those that the text finds.
 * @param touched Whether the user typed in the box, which is empty on purpose then.
 */
export function offersOf(
  held: ParameterView,
  choices: ParameterChoices,
  text: string,
  objects: readonly Listed[],
  touched = false,
): Offers {
  const known = knownOf(choices);
  const wanted = wordsOf(text);
  const value = text === "" ? null : typedIn(choices, text, held.typed);
  if (text.trim() === "") {
    const all = browsed(held, choices, known, touched);
    // A space between two texts, say. Quoted, or nobody would see it.
    const spaces = { key: "typed", group: "typed", text: `“${text}”` } as const;
    if (value !== null) all.offers.unshift({ ...spaces, value: typedValue(value) });
    return all;
  }

  const typed: Offer[] =
    value === null ? [] : [{ key: "typed", group: "typed", text: value, value: typedValue(value) }];
  const found = known
    .map((offer) => ({ offer, score: matchOf(offer.words, wanted) * offer.weight }))
    .filter(({ score }) => score > 0 && wanted.length > 0)
    .sort((one, other) => other.score - one.score);
  // What is made of the trigger's own is before the objects, and those before all else.
  const isFirst = ({ offer }: { offer: Known }) => offer.group === "ready" && offer.weight > 1;
  return {
    offers: [
      ...typed,
      ...found.filter(isFirst).map(({ offer }) => offer),
      ...objects.map(offerOfObject),
      ...found.filter((each) => !isFirst(each)).map(({ offer }) => offer),
    ].slice(0, mostFound),
    more: {},
  };
}

function browsed(
  held: ParameterView,
  { ready, lines }: ParameterChoices,
  known: readonly Known[],
  touched: boolean,
): Offers {
  const more: Offers["more"] = {};
  const now: Offer[] =
    held.kind === "none" ? [] : [{ key: "now", group: "now", text: bare(held), value: null }];
  const isText = held.kind === "value";
  const empty = lines && !(isText && held.typed === "") ? [emptyText] : [];
  const first = isText && touched ? [...empty, ...now] : [...now, ...empty];
  const groups: OfferGroup[] = [
    "ready",
    "preset",
    "region",
    "thing",
    "variable",
    "function",
    "file",
    "empty",
  ];
  const offers = groups.flatMap((group) => {
    const all = known.filter((each) => each.group === group && !isRare(each));
    if (all.length > mostOfGroup) more[group] = all.length - mostOfGroup;
    return all.slice(0, mostOfGroup);
  });
  return { offers: [...first, ...offers], more };

  // What is seldom meant has to be asked for.
  function isRare({ key }: Known): boolean {
    return key.startsWith("ready ") && (ready[Number(key.slice("ready ".length))]?.rare ?? false);
  }
}
