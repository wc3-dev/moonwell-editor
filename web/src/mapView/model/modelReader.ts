/**
 * Reads the files of models, which takes some milliseconds for each: a map in Definitive Edition has hundreds, and the page is
 * to go on while they load. So workers read them, some at the same time.
 */
import type { GraphicsMode } from "../../bridge/index.ts";
import { type MapModel, modelOf, type Pose } from "./model.ts";
import type { ModelAnswer, ModelAsk } from "./modelWorker.ts";

/** What a worker has yet to read: how many bytes, and what is done with the model. */
type Waiting = { bytes: number; end: (model: MapModel | null) => void };

/** A worker, and what it has yet to read, by its numbers in the order it was given. */
type Reader = { worker: Worker; waiting: Map<number, Waiting> };

/** The most workers: with more, the rest of what loads a map leaves them waiting. */
const most = 6;

let readers: Reader[] | null = null;
let last = 0;

/** Starts the workers, so that they are ready once there is something to read. */
export function startReaders(): Reader[] {
  if (readers) return readers;
  // A browser without them, as the tests' is, reads in the page.
  const count = typeof Worker === "undefined" ? 0 : Math.min(navigator.hardwareConcurrency, most);
  readers = Array.from({ length: count }, startReader);
  return readers;
}

function startReader(): Reader {
  const worker = new Worker(new URL("./modelWorker.ts", import.meta.url), { type: "module" });
  const reader: Reader = { worker, waiting: new Map() };
  const end = (number: number | undefined, model: MapModel | null) => {
    const waiting = number === undefined ? undefined : reader.waiting.get(number);
    if (number === undefined || !waiting) return;
    reader.waiting.delete(number);
    waiting.end(model);
  };
  worker.addEventListener("message", ({ data }: MessageEvent<ModelAnswer>) => {
    end(data.number, data.model);
  });
  // An answer that does not come over says not to what: it is to the first that waits, as it reads one after the other.
  worker.addEventListener("messageerror", () => end([...reader.waiting.keys()][0], null));
  // One that did not start, or broke, reads nothing any more. The others go on, and without any the page reads.
  worker.addEventListener("error", () => {
    readers = readers?.filter((each) => each !== reader) ?? null;
    worker.terminate();
    for (const number of [...reader.waiting.keys()]) end(number, null);
  });
  return reader;
}

/** How many bytes of files it has yet to read. */
const bytesOf = ({ waiting }: Reader): number =>
  [...waiting.values()].reduce((sum, { bytes }) => sum + bytes, 0);

/** What the view draws of a model's file in a pose; null when it cannot be read. */
export function readApart(
  bytes: Uint8Array,
  pose: Pose,
  mode: GraphicsMode,
): Promise<MapModel | null> {
  const [first, ...others] = startReaders();
  if (!first) return Promise.resolve(modelOf(bytes, pose, mode));
  const { worker, waiting } = others.reduce(
    (least, each) => (bytesOf(each) < bytesOf(least) ? each : least),
    first,
  );
  const number = ++last;
  const own = bytes.slice();
  return new Promise((end) => {
    waiting.set(number, { bytes: bytes.length, end });
    worker.postMessage({ number, bytes: own, pose, mode } satisfies ModelAsk, [own.buffer]);
  });
}
