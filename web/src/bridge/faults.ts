/** What goes wrong in the page's own code, for the core's log of errors. */

/** How much of one is sent: the core's log has no more of it either. */
const most = 16_000;

/** Converts an arbitrary thrown value to text without crashing on null-prototype objects. */
export function safeText(error: unknown): string {
  try {
    return String(error);
  } catch {
    return Object.prototype.toString.call(error);
  }
}

/** What a fault is and where in the code it came from, with what caused it. */
export function faultText(error: unknown, seen = new Set<unknown>()): string {
  if (!(error instanceof Error)) return safeText(error).slice(0, most);
  if (seen.has(error)) return `[cyclic cause: ${error.name}: ${error.message}]`;
  seen.add(error);
  const { cause, message, name, stack } = error;
  // Chrome's stack begins with the name and the message, but for an error whose message was changed since.
  const text = stack?.includes(message) ? stack : `${name}: ${message}\n${stack ?? ""}`;
  return `${text.trim()}${cause ? `\nbecause of ${faultText(cause, seen)}` : ""}`.slice(0, most);
}

/**
 * Whether what was thrown is no fault: the browser puts off to the next frame telling a list of its new size, or the code editor gave up
 * something that is not needed any more.
 */
function isNone(error: unknown, message = ""): boolean {
  return (
    message.startsWith("ResizeObserver loop") ||
    (error instanceof Error && ["Canceled", "AbortError"].includes(error.name))
  );
}

/**
 * Passes on every error that nothing in the page catches.
 * @param log Takes how it came out, and the error.
 * @returns What stops that.
 */
export function followFaults(log: (where: string, error: unknown) => void): () => void {
  const stop = new AbortController();
  const { signal } = stop;
  window.addEventListener(
    "error",
    ({ colno, error, filename, lineno, message }) => {
      if (isNone(error, message)) return;
      log("not caught", error ?? `${message}\n    at ${filename}:${lineno}:${colno}`);
    },
    { signal },
  );
  window.addEventListener(
    "unhandledrejection",
    ({ reason }) => {
      if (!isNone(reason)) log("not caught in a promise", reason);
    },
    { signal },
  );
  return () => stop.abort();
}
