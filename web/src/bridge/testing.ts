/** Cores for the page's tests, in place of the real one at the other end of the connection. */
import { isDeepStrictEqual } from "node:util";
import type { ErrorCode, MapInfo, PlacedThing, ThingTable } from "@wc3-dev/moonwell-editor-bridge";
import campaigning from "@wc3-dev/moonwell-editor-bridge/samples/edit-a-campaign.json";
import editing from "@wc3-dev/moonwell-editor-bridge/samples/edit-a-unit.json";
import shaping from "@wc3-dev/moonwell-editor-bridge/samples/edit-the-terrain.json";
import joining from "@wc3-dev/moonwell-editor-bridge/samples/join-terrain.json";
import looking from "@wc3-dev/moonwell-editor-bridge/samples/look-at-a-map.json";
import making from "@wc3-dev/moonwell-editor-bridge/samples/make-an-object.json";
import settingUp from "@wc3-dev/moonwell-editor-bridge/samples/set-up-a-map.json";
import starting from "@wc3-dev/moonwell-editor-bridge/samples/start.json";
import type { Connection } from "./connection.ts";
import type { Use, When } from "./sharedFiles.ts";

type Told = { event: string; payload: unknown };
type Asked = { command: string; args: unknown };
type Reply = { ok: boolean; result?: unknown; error?: { code: string; message: string } };
/** A file the page loaded by its address; its bytes are in base 64. */
export type Loaded = { file: string; query: string; type: string; bytes: string };

/** What a core does with a message: what it tells first, and its reply. */
type Answer = Reply & { told?: Told[] };

/** A core that answers what the test says. */
export class FakeCore implements Connection {
  readonly files = "http://core";
  /** The messages the page sent. */
  readonly asked: Asked[] = [];
  /** Those the test has no answer for. */
  readonly unanswered: Asked[] = [];
  readonly #answer: (asked: Asked) => Answer | undefined;
  readonly #loaded: Loaded[];
  #receive: (text: string) => void = () => {};
  /** Breaks the connection. */
  lose = () => {};

  /** @param loaded The files it has. */
  constructor(answer: (asked: Asked) => Answer | undefined, loaded: Loaded[] = []) {
    this.#answer = answer;
    this.#loaded = loaded;
  }

  async read<T>(address: string, use: Use<T>, _when?: When): Promise<T | null> {
    const found = this.#loaded.find(({ file, query }) => address === file + query);
    return found ? use(new Uint8Array(Buffer.from(found.bytes, "base64"))) : null;
  }

  /** The names of the messages the page sent. */
  get names(): string[] {
    return this.asked.map((each) => each.command);
  }

  listen(receive: (text: string) => void, lost: () => void): void {
    this.#receive = receive;
    this.lose = lost;
  }

  send(text: string): void {
    const { id, command, args } = JSON.parse(text);
    const asked = { command, args };
    this.asked.push(asked);
    const answer = this.#answer(asked);
    // What it is only told has no reply.
    if (id === undefined) return;
    if (!answer) this.unanswered.push(asked);
    setTimeout(() => this.reply(id, answer ?? refused("failed", `Nothing answers ${text}`)));
  }

  /** Answers the message with an id. */
  reply(id: number, { told = [], ...reply }: Answer): void {
    this.tell(...told);
    this.#receive(JSON.stringify({ id, ...reply }));
  }

  /** Tells the page something on the core's own. */
  tell(...told: Told[]): void {
    for (const each of told) this.#receive(JSON.stringify(each));
  }
}

/** The reply of a message that worked. */
export function answered(result: unknown = null, ...told: Told[]): Answer {
  return { ok: true, result, told };
}

/** The reply of a message the core refused. */
export function refused(code: ErrorCode, message = `Refused: ${code}`): Answer {
  return { ok: false, error: { code, message } };
}

/** A map folder at a path, with nothing known of it but what is given. */
export function mapAt(path: string, more: Partial<MapInfo> = {}): MapInfo {
  const unknown = { expansion: null, problems: [], isCampaign: false, campaign: null };
  return { name: path, path, archive: false, ...unknown, ...more };
}

const ids = new Map<string, number>();

/** The number of the map at a path, for a test in which each path is another map to the user, and the same one is read again. */
export function idOf(path: string): number {
  const id = ids.get(path) ?? ids.size + 1;
  ids.set(path, id);
  return id;
}

/** Some things as `terrain.things` answers them, each with a look of its own. */
export function tableOf(things: readonly PlacedThing[]): ThingTable {
  const column = <K extends keyof PlacedThing>(name: K) => things.map((thing) => thing[name]);
  return {
    looks: things.map((thing) => ({ ...thing })),
    look: things.map((_, at) => at),
    number: column("number"),
    ref: things.map(({ ref }) => ref ?? ""),
    x: column("x"),
    y: column("y"),
    z: column("z"),
    facing: column("facing"),
    scaleX: column("scaleX"),
    scaleY: column("scaleY"),
    scaleZ: column("scaleZ"),
    roll: column("roll"),
    pitch: column("pitch"),
    circle: column("circle"),
    scale: column("scale"),
    fileFacing: things.map(({ fileFacing, facing }) => fileFacing ?? facing),
  };
}

/** A core for the start of a page whose user has settings, a theme and two recent maps, one of which is gone. */
export function start(): FakeCore {
  return recorded(starting);
}

/** A core for the conversation in which a map is opened, and a Footman's hit points are set, undone, set again and saved. */
export function editAUnit(): FakeCore {
  return recorded(editing);
}

/** A core for the conversation in which a map is opened, and a hero is made from the Paladin and deleted. */
export function makeAnObject(): FakeCore {
  return recorded(making);
}

/** A core for the conversation in which a map with terrain is opened and looked at. */
export function lookAtAMap(): FakeCore {
  return recorded(looking);
}

/**
 * A core for the conversation in which a map with terrain is opened, its ground raised, a cliff made and undone, a start
 * location placed and a region drawn, and all saved.
 */
export function editTheTerrain(): FakeCore {
  return recorded(shaping);
}

/** A core for the conversation in which a new campaign gets a map, and a button for it that is changed, and is saved. */
export function editACampaign(): FakeCore {
  return recorded(campaigning);
}

/** A core for the conversation in which a map gets another name and its first player another race. */
export function setUpAMap(): FakeCore {
  return recorded(settingUp);
}

/** A core for the conversation in which the terrain of a map is to be joined to the open one, which has tiles that the game lacks. */
export function joinTerrain(): FakeCore {
  return recorded(joining);
}

/** What the page may keep in the user's settings at any time. It changes nothing the page is told of. */
const kept = ["settings.write", "settings.keep", "settings.keepInList"];

/**
 * A core that answers as the real one did in a recorded conversation (the bridge package's `samples/`), so a test sees what
 * the core sends and not what its writer believes it sends. The page must do what changes something in the recording's
 * order; what it only reads in between it may ask in any order, as often as it likes.
 */
function recorded(sample: unknown): FakeCore {
  const start: Told[] = [];
  const loaded: Loaded[] = [];
  const exchanges: (Asked & { answer: Answer })[] = [];
  let told = start;
  let asked: Asked | undefined;
  for (const line of sample as (Told | Asked | Reply | Loaded)[]) {
    if ("event" in line) told.push(line);
    else if ("file" in line) loaded.push(line);
    else if ("command" in line) {
      asked = line;
      told = [];
    } else if (asked) exchanges.push({ ...asked, answer: { ...line, told } });
  }

  const changes = (exchange: { answer: Answer }) => exchange.answer.told?.length !== 0;
  // The last exchange that changed something: the page is between it and the next one.
  let at = -1;
  const core = new FakeCore((wanted) => {
    if (kept.includes(wanted.command)) return answered();
    // The page asks for these whenever it shows them, as a map can go while it runs.
    if (wanted.command === "settings.recentMaps") {
      return exchanges.find(({ command }) => command === wanted.command)?.answer;
    }
    const next = exchanges.findIndex((exchange, index) => index > at && changes(exchange));
    const found = exchanges.findIndex(
      ({ command, args }, index) => index > at && isDeepStrictEqual({ command, args }, wanted),
    );
    if (found < 0 || (next >= 0 && found > next)) return undefined;
    if (found === next) at = found;
    return exchanges[found]?.answer;
  }, loaded);
  setTimeout(() => core.tell(...start));
  return core;
}
