/** Finds the functions and parameters of a trigger by their paths. */
import type { FunctionView, ParameterView, TriggerView } from "../bridge/index.ts";

/** Where a function is: the list it is in, whose it is, and its place there. */
export type Spot = {
  /** The path of the function whose block it is in; null for the trigger's own lists. */
  parent: string | null;
  /** The block's number; 0 for the trigger's own lists. */
  branch: number;
  list: FunctionView[];
  index: number;
};

const listsOf = ({ events, conditions, actions }: TriggerView) => [events, conditions, actions];

/** Where a function of a trigger is; null when it has none at the path. */
export function spotOf(trigger: TriggerView, path: string): Spot | null {
  const inList = (list: FunctionView[], parent: string | null, branch: number): Spot | null => {
    const index = list.findIndex((each) => each.path === path);
    if (index >= 0) return { parent, branch, list, index };
    for (const each of list) {
      for (const { branch, functions } of each.blocks) {
        const found = inList(functions, each.path, branch);
        if (found) return found;
      }
    }
    return null;
  };
  for (const list of listsOf(trigger)) {
    const found = inList(list, null, 0);
    if (found) return found;
  }
  return null;
}

/** The parameters of a function, as its sentence names them. */
export const parametersOf = ({ sentence }: FunctionView): ParameterView[] =>
  sentence.flatMap(({ parameter }) => parameter ?? []);

/** Whether its sentence says more than its title: what holds others and has no parameter says the same in both. */
export const saysMore = (function_: FunctionView): boolean =>
  function_.blocks.length === 0 || parametersOf(function_).length > 0;

/** The function with an id, wherever it is in a trigger; null when it has none. */
export function functionWith(trigger: TriggerView, id: number): FunctionView | null {
  const inList = (list: FunctionView[]): FunctionView | null => {
    for (const each of list) {
      if (each.id === id) return each;
      const inside = inList(each.blocks.flatMap(({ functions }) => functions));
      if (inside) return inside;
    }
    return null;
  };
  return inList(listsOf(trigger).flat());
}
