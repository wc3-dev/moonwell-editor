/** For the tests of what has functions: functions and parameters, of which a test gives only what it cares about. */
import type { FunctionView, ParameterView } from "../bridge/index.ts";

export function parameterOf(path: string, more: Partial<ParameterView> = {}): ParameterView {
  const text = more.text ?? "Unit";
  const nothing = { name: "Unit", kind: "none", value: "", typed: "" } as const;
  return { path, ...nothing, function: null, index: null, ...more, text };
}

let functions = 0;

/** A function whose sentence is its title, then each of its parameters. It has an id of its own, but for one that is given. */
export function functionOf(
  path: string,
  title: string,
  more: Partial<FunctionView> & { parameters?: ParameterView[] } = {},
): FunctionView {
  const { parameters = [], ...given } = more;
  return {
    id: ++functions,
    path,
    name: title.replaceAll(" ", ""),
    kind: "action",
    title,
    category: "TC_UNIT",
    enabled: true,
    sentence: [
      { text: `${title} `, parameter: null },
      ...parameters.map((parameter) => ({ text: parameter.text, parameter })),
    ],
    blocks: [],
    ...given,
  };
}
