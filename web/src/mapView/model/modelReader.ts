/**
 * Reads the files of models, which takes some milliseconds for each: a map in Definitive Edition has hundreds, and the page is
 * to go on while they load. So workers read them, some at the same time.
 */
import type { GraphicsMode } from "../../bridge/index.ts";
import { type MapModel, modelOf, type Pose } from "./model.ts";
import type { ModelAnswer, ModelAsk } from "./modelWorker.ts";

/** A worker, and how many bytes of files it has yet to read. */
type Reader = { worker: Worker; bytes: number };

/** The most workers: with more, the rest of what loads a map leaves them waiting. */
const most = 6;

let readers: Reader[] | null = null;
let last = 0;

/** Starts the workers, so that they are ready once there is something to read. */
export function startReaders(): Reader[] {
  if (readers) return readers;
  // A browser without them, as the tests' is, reads in the page.
  const count = typeof Worker === "undefined" ? 0 : Math.min(navigator.hardwareConcurrency, most);
  readers = Array.from({ length: count }, () => ({
    worker: new Worker(new URL("./modelWorker.ts", import.meta.url), { type: "module" }),
    bytes: 0,
  }));
  return readers;
}

/** What the view draws of a model's file in a pose; null when it cannot be read. */
export function readApart(
  bytes: Uint8Array,
  pose: Pose,
  mode: GraphicsMode,
): Promise<MapModel | null> {
  const [first, ...others] = startReaders();
  if (!first) return Promise.resolve(modelOf(bytes, pose, mode));
  const reader = others.reduce((least, each) => (each.bytes < least.bytes ? each : least), first);
  const { worker } = reader;
  const number = ++last;
  const own = bytes.slice();
  reader.bytes += bytes.length;
  return new Promise((resolve) => {
    const end = (model: MapModel | null) => {
      reader.bytes -= bytes.length;
      worker.removeEventListener("message", answered);
      worker.removeEventListener("error", failed);
      resolve(model);
    };
    const answered = ({ data }: MessageEvent<ModelAnswer>) => {
      if (data.number === number) end(data.model);
    };
    // One that did not start reads nothing.
    const failed = () => end(null);
    worker.addEventListener("message", answered);
    worker.addEventListener("error", failed);
    worker.postMessage({ number, bytes: own, pose, mode } satisfies ModelAsk, [own.buffer]);
  });
}
