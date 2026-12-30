import { errorText } from "../bridge/index.ts";
import type { Shell } from "./subject.ts";

/** Shows in the status bar what went wrong. */
export function sayWhy(shell: Pick<Shell, "say">, error: unknown): void {
  shell.say(errorText(error), { warn: true });
}

/** Does something that the core can refuse, and shows why when it does. True when it worked. */
export async function tried(
  shell: Pick<Shell, "say">,
  work: () => Promise<unknown>,
): Promise<boolean> {
  try {
    await work();
    return true;
  } catch (error) {
    sayWhy(shell, error);
    return false;
  }
}
