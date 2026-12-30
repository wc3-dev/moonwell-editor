/** The lines of an opened trigger, for the keys that go along them. */
import type { FunctionView, TriggerView } from "../bridge/index.ts";

/** Every function that shows, from top to bottom: those of a block that is closed do not. */
export function linesOf(
  { events, conditions, actions }: TriggerView,
  isClosed: (function_: FunctionView, block: FunctionView["blocks"][number]) => boolean,
): FunctionView[] {
  const under = (list: FunctionView[]): FunctionView[] =>
    list.flatMap((each) => [
      each,
      ...each.blocks.flatMap((block) => (isClosed(each, block) ? [] : under(block.functions))),
    ]);
  return under([...events, ...conditions, ...actions]);
}

/** Whether a key types a letter. */
export const isLetter = ({ key, ctrlKey, metaKey, altKey }: KeyboardEvent): boolean =>
  key.length === 1 && key !== " " && !ctrlKey && !metaKey && !altKey;
