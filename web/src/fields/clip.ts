/**
 * Pasting a copied value into another field, as World Editor does (mdlsvensson, 2026-10-27): only into one that can hold it. A
 * total of dice is copied as its range, which goes into any other total (mdlsvensson, 2026-10-28).
 */
import type { FieldType, FieldView } from "../bridge/index.ts";
import { kindsOf } from "../lists/index.ts";
import { rangeOf, valuesFor } from "./dice.ts";
import { type Item, isTotal } from "./rows.ts";
import { idsOf } from "./values.ts";

const numbers: FieldType[] = ["int", "float"];
const objects: FieldType[] = ["objectList", "objectRef"];

/** Whether a copied value can go into a field, or a total into another. */
export function fits(from: Item, to: Item): boolean {
  if (isTotal(from) || isTotal(to)) return isTotal(from) && isTotal(to);
  if (numbers.includes(from.type) && numbers.includes(to.type)) {
    return to.type === "float" || /^-?\d+$/.test(from.value.trim());
  }
  if (objects.includes(from.type) && objects.includes(to.type)) {
    const [held, takes] = [kindsOf(from.listOf), kindsOf(to.listOf)];
    if (held.length === 0 || !held.every((kind) => takes.includes(kind))) return false;
    return to.type === "objectList" || idsOf(from.value).length <= 1;
  }
  return from.type === to.type && from.choice === to.choice;
}

/** The values that put a copied one into a field or a total it fits. */
export function pasted(from: Item, to: Item): { field: FieldView; value: string }[] {
  if (isTotal(from)) return isTotal(to) ? valuesFor(to, rangeOf(from)) : [];
  return isTotal(to) ? [] : [{ field: to, value: from.value }];
}
