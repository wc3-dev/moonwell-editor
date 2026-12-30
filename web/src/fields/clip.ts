/**
 * Pasting a copied value into another field, as World Editor does (mdlsvensson, 2026-10-27): only into one that can hold it. A
 * total of dice is copied as its range, which goes into any other total (mdlsvensson, 2026-10-28).
 */
import type { ChoiceList, FieldType, FieldView } from "../bridge/index.ts";
import { kindsOf } from "../lists/index.ts";
import { rangeOf, valuesFor } from "./dice.ts";
import { type Item, isTotal } from "./rows.ts";
import { idsOf } from "./values.ts";

const numbers: FieldType[] = ["int", "float"];
const objects: FieldType[] = ["objectList", "objectRef"];

/**
 * A field's value as one that can be set. The game's data leave many out, which show as 0 or False. Null for a choice of one
 * value without any, which shows as None and is not among its choices.
 *
 * @param list The values that a choice is one of, or holds any of.
 */
export function settable({ type, value }: FieldView, list?: ChoiceList): string | null {
  if (value.trim() !== "") return value;
  if (numbers.includes(type) || type === "bool") return "0";
  if (type !== "choice" || !list) return value;
  if (!list.flags) return null;
  return list.store === "int" ? "0" : value;
}

/** Whether a copied value can go into a field, or a total into another. */
export function fits(from: Item, to: Item, list?: ChoiceList): boolean {
  if (isTotal(from) || isTotal(to)) return isTotal(from) && isTotal(to);
  if (numbers.includes(from.type) && numbers.includes(to.type)) {
    return to.type === "float" || /^-?\d+$/.test((settable(from) ?? "").trim());
  }
  if (objects.includes(from.type) && objects.includes(to.type)) {
    const [held, takes] = [kindsOf(from.listOf), kindsOf(to.listOf)];
    if (held.length === 0 || !held.every((kind) => takes.includes(kind))) return false;
    return to.type === "objectList" || idsOf(from.value).length <= 1;
  }
  if (from.type !== to.type || from.choice !== to.choice) return false;
  // None goes only where it is the standard.
  return settable(from, list) !== null || to.base.trim() === "";
}

/**
 * The values that put a copied one into a field or a total it fits; null for the standard.
 * @param older Whether other values are on their way to it (`valuesFor`).
 */
export function pasted(
  from: Item,
  to: Item,
  list?: ChoiceList,
  older = false,
): { field: FieldView; value: string | null }[] {
  if (isTotal(from)) return isTotal(to) ? valuesFor(to, rangeOf(from), older) : [];
  return isTotal(to) ? [] : [{ field: to, value: settable(from, list) }];
}
