/** What the fields' values say, as World Editor shows them (mdlsvensson, 2026-10-27), and which editor each has. */
import type { ChoiceEntry, ChoiceList, FieldView } from "../bridge/index.ts";
import { t } from "../controls/index.ts";
import { fullName, kindsOf, type ObjectLists } from "../lists/index.ts";

/** The parts of a field that say what kind of value it holds. */
export type Holds = Pick<FieldView, "type" | "choice" | "listOf" | "meta">;

/** How a value is edited. */
export type Editor = "number" | "switch" | "choice" | "flags" | "objects" | "text";

/** The types World Editor shows as None when they hold nothing. A list of models, such as an ability's art, shows nothing. */
const sayNone = new Set([
  "model",
  "icon",
  "texture",
  "soundLabel",
  "unitSound",
  "orderString",
  "pathingTexture",
  "shadowTexture",
  "uberSplat",
  "lightningEffect",
]);

/** Says what values are, by World Editor's lists of values and the names of the objects. */
export class FieldValues {
  readonly #choices: (name: string) => ChoiceList | undefined;
  readonly #lists: Pick<ObjectLists, "findIn">;

  /** @param choices A list of values by its name; undefined while it is not there. */
  constructor(
    choices: (name: string) => ChoiceList | undefined,
    lists: Pick<ObjectLists, "findIn">,
  ) {
    this.#choices = choices;
    this.#lists = lists;
  }

  /** The values a field's is one of, or holds any of; undefined where it can be any. */
  listOf(field: Holds): ChoiceList | undefined {
    return field.choice === null ? undefined : this.#choices(field.choice);
  }

  editorOf(field: Holds): Editor {
    const list = this.listOf(field);
    if (list) return list.flags ? "flags" : "choice";
    switch (field.type) {
      case "int":
      case "float":
        return "number";
      case "bool":
        return "switch";
      case "objectList":
      case "objectRef":
        return kindsOf(field.listOf).length > 0 ? "objects" : "text";
      default:
        return "text";
    }
  }

  /** What a field's value says. */
  textOf(field: FieldView): string {
    return this.#say(field, field.value, field.fileNames);
  }

  /** What its standard value says. */
  standardOf(field: FieldView): string {
    return this.#say(field, field.base, field.baseFileNames);
  }

  /** What one of a field's values would say. */
  textFor(field: Holds, value: string): string {
    return this.#say(field, value, null);
  }

  /** What it says when it holds nothing. */
  emptyOf(field: Holds): string {
    const list = this.listOf(field);
    if (list) return list.flags ? "" : t("value.none");
    switch (field.type) {
      case "int":
        return "0";
      case "float":
        return "0.000";
      case "bool":
        return t("value.false");
      case "choice":
        return t("value.none");
      default:
        return sayNone.has(field.meta ?? "") ? t("value.none") : "";
    }
  }

  #say(field: Holds, value: string, fileNames: string | null): string {
    if (value.trim() === "") return this.emptyOf(field);
    const list = this.listOf(field);
    // A path among the shadows World Editor offers may be another one, of which the objects with it say more.
    if (list && (field.type === "choice" || entryOf(list, value))) return labelsOf(list, value);
    if (fileNames !== null) return fileNames;
    switch (field.type) {
      case "objectList":
      case "objectRef":
        return idsOf(value)
          .map((id) => this.nameOf(field, id))
          .join(", ");
      case "bool":
        return { "1": t("value.true"), "0": t("value.false") }[value] ?? value;
      case "float":
        return realText(value);
      default:
        return value;
    }
  }

  /** The name of an object a field holds, without its suffix in a list of skins; its id when there is no such object. */
  nameOf(field: Holds, id: string): string {
    const entry = this.#lists.findIn(field.listOf, id)?.entry;
    if (!entry) return id;
    return field.meta === "abilitySkinList" ? entry.name : fullName(entry);
  }
}

/** The other value of a field that is true or false. */
export const turned = ({ value }: Pick<FieldView, "value">): string => (value === "1" ? "0" : "1");

/** A real number with three decimals, `0.150`; another text as it is. */
export function realText(value: string): string {
  const number = Number(value);
  return value.trim() === "" || !Number.isFinite(number) ? value : number.toFixed(3);
}

/** The entry a value stands for, in any of its spellings (`invu` for `invulnerable`) and whatever its case. */
export function entryOf(list: ChoiceList, value: string): ChoiceEntry | undefined {
  const wanted = value.toLowerCase();
  return list.entries.find((entry) =>
    [entry.value, ...entry.alternates].some((spelling) => spelling.toLowerCase() === wanted),
  );
}

function labelsOf(list: ChoiceList, value: string): string {
  if (!list.flags) return entryOf(list, value)?.label ?? value;
  const labels = flagsOf(list, value).flatMap((flag) => {
    const entry = entryOf(list, flag);
    // World Editor does not show a bit it does not list (mdlsvensson, 2026-10-28).
    if (list.store === "int" && (!entry || entry.hidden)) return [];
    return [entry?.label ?? flag];
  });
  return labels.length === 0 ? t("value.none") : labels.join(", ");
}

/** The ids, or other words, that a value lists between commas. */
export function idsOf(value: string): string[] {
  return value
    .split(",")
    .map((id) => id.trim())
    .filter(Boolean);
}

/**
 * The flags a value holds, each once, as their list spells them; one that is not in the list as it is written. Those stored
 * as a number are the values of its bits: 6 holds 2 and 4 (mdlsvensson, 2026-10-28).
 */
export function flagsOf(list: ChoiceList, value: string): string[] {
  if (list.store !== "int") {
    return [...new Set(idsOf(value).map((flag) => entryOf(list, flag)?.value ?? flag))];
  }
  const number = Number.parseInt(value, 10);
  return Array.from({ length: 32 }, (_, bit) => (1 << bit) >>> 0)
    .filter((bit) => (number & bit) !== 0)
    .map(String);
}

/** The value that holds these flags: the sum of their bits, or a list in the order of theirs, with the unknown ones last. */
export function flagsValue(list: ChoiceList, flags: string[]): string {
  if (list.store === "int") return String(flags.reduce((sum, flag) => sum | Number(flag), 0));
  const known = list.entries.map((entry) => entry.value);
  return [
    ...known.filter((flag) => flags.includes(flag)),
    ...flags.filter((flag) => !known.includes(flag)),
  ].join(",");
}
