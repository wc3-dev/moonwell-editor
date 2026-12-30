import type { ObjectUser, ObjectView } from "../bridge/index.ts";
import { idsOf } from "../fields/index.ts";
import { kindsOf, type ObjectLists } from "../lists/index.ts";

/**
 * The objects an object's fields name, such as its abilities and what it trains: each once, in the order of the fields, with
 * the labels of those that name it. One that is not in the lists has no name.
 */
export function usesOf(object: ObjectView, lists: Pick<ObjectLists, "findIn">): ObjectUser[] {
  const uses = new Map<string, ObjectUser>();
  for (const { listOf, value, label } of object.fields) {
    const [likely] = kindsOf(listOf);
    if (!likely) continue;
    for (const id of idsOf(value)) {
      const found = lists.findIn(listOf, id);
      const kind = found?.kind ?? likely;
      const key = `${kind}:${id}`;
      const use = uses.get(key) ?? {
        kind,
        id,
        name: found?.entry.name ?? "",
        suffix: found?.entry.suffix ?? "",
        fields: [],
      };
      if (!use.fields.includes(label)) use.fields.push(label);
      uses.set(key, use);
    }
  }
  return [...uses.values()];
}
