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

/** The parameter at a path of a trigger; null when it has none there. */
export function parameterAt(trigger: TriggerView, path: string): ParameterView | null {
  const inFunction = ({ sentence, blocks }: FunctionView): ParameterView | null => {
    for (const { parameter } of sentence) {
      const found = parameter && inParameter(parameter);
      if (found) return found;
    }
    return inLists(blocks.map(({ functions }) => functions));
  };
  const inParameter = (parameter: ParameterView): ParameterView | null => {
    if (parameter.path === path) return parameter;
    const inside = parameter.function && inFunction(parameter.function);
    return inside || (parameter.index && inParameter(parameter.index));
  };
  const inLists = (lists: FunctionView[][]): ParameterView | null => {
    for (const each of lists.flat()) {
      const found = inFunction(each);
      if (found) return found;
    }
    return null;
  };
  return inLists(listsOf(trigger));
}
