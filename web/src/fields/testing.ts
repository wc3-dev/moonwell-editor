import type { FieldView } from "../bridge/index.ts";

/** A field for a test, which gives only what it cares about. */
export function fieldOf(given: Partial<FieldView> & { id: string }): FieldView {
  return {
    label: given.id,
    category: "stats",
    sort: "",
    type: "int",
    choice: null,
    listOf: null,
    level: 0,
    value: "0",
    base: "0",
    changed: false,
    skin: false,
    warning: null,
    modes: null,
    asset: null,
    meta: null,
    data: 0,
    maxLength: null,
    ...given,
  };
}
