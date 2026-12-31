/** The parameters of a function, by the paths that the core gives them. */
import type { FunctionView, ParameterView } from "../bridge/index.ts";
import { t } from "../controls/index.ts";

/** The parameter that is open, with what it is in. */
export type OpenParameter = {
  /** The parameter itself. */
  held: ParameterView;
  /** The function it is one of. */
  function: FunctionView;
  /** The function that all of it is in and the parameters around it, the outermost first. */
  around: { name: string; path: string }[];
};

/** The parameters of a function, as its sentence names them. */
export const parametersOf = ({ sentence }: FunctionView): ParameterView[] =>
  sentence.flatMap(({ parameter }) => parameter ?? []);

/** Some parameters and all that is in them, in the order they are read: each before what it is made of. */
export const withInner = (parameters: readonly ParameterView[]): ParameterView[] =>
  parameters.flatMap((each) => {
    const inner = each.function ? parametersOf(each.function) : each.index ? [each.index] : [];
    return [each, ...withInner(inner)];
  });

/** What a function does or asks, in words. */
export const textOf = ({ sentence }: FunctionView): string =>
  sentence.map(({ text }) => text).join("");

/** The innermost parameter that a function still has on the way along a path, which starts after the function's own. */
export function openIn(function_: FunctionView, path: string): OpenParameter | null {
  const around = [{ name: function_.title, path: "" }];
  let open: OpenParameter | null = null;
  let at = function_.path;
  let [holder, parameters] = [function_, parametersOf(function_)];
  for (const step of path.split("/")) {
    at = `${at}/${step}`;
    const held = parameters.find((each) => each.path === at);
    if (!held) break;
    open = { held, function: holder, around: [...around] };
    around.push({ name: held.name || t("parameter.index"), path: at });
    if (held.function) [holder, parameters] = [held.function, parametersOf(held.function)];
    else parameters = held.index ? [held.index] : [];
  }
  return open;
}
