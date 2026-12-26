import { tick } from "svelte";
import {
  bytes,
  errorText,
  type GraphicsMode,
  keepSame,
  type MapInfo,
  type PlacedThing,
  part,
  readThings,
  type Scene,
  type TerrainChanges,
  thingsOf,
} from "../bridge/index.ts";
import type { OpenMap } from "../controls/index.ts";
import type { Graphics, MapView } from "../mapView/index.ts";

const messages = part("terrain");

/** What is to be drawn: an open map as it stands now, in a graphics mode, at an hour, and whether its pathing is needed. */
export type Wanted = {
  map: OpenMap;
  mode: GraphicsMode;
  hour: number;
  pathing: boolean;
  /** The map's own files that have changed since it was read, the last at the end. */
  files: readonly string[];
};

/** The hour whose lights the scene has. */
export const noon = 12;

/** What is drawn: which map in which mode, and how far its edits are taken over. */
type Taken = {
  info: MapInfo;
  mode: GraphicsMode;
  /** The core's number for the edits the view has. */
  number: number;
  terrain: number;
  objects: number;
  light: number;
  /** The hour it is lit at. */
  hour: number;
  pathing: boolean;
  /** How many of the changed files it was loaded after. */
  files: number;
};

/**
 * The open map as the view draws it, kept in step with the core: the whole of it once, and from then on only what an edit,
 * an undo or a redo changed. It asks for one thing at a time, so edits that come faster than they are drawn are drawn
 * together.
 */
export class DrawnMap {
  readonly #view: MapView;
  /** Goes up each time the view shows something else, for what reads it. */
  #changes = $state(0);
  /** Goes up only when things came, went or turned into another type. */
  #cast = $state(0);
  /** Goes up each time the whole of it was taken: its size, its tileset or its list of tiles may be another. */
  scenes = $state(0);
  /** Whether what is wanted is drawn, but for its last edits. */
  ready = $state(false);
  /** Why it could not be drawn; "" when it could. */
  problem = $state("");
  graphics = $state.raw<Graphics>("card");

  #wanted: Wanted | null = null;
  #taken: Taken | null = null;
  /** The map as it was read from disk when the view last got the whole of it. */
  #read: MapInfo | null = null;
  /** The asking under way; null when all that is wanted is there. */
  #asking: Promise<void> | null = null;

  constructor(view: MapView) {
    this.#view = view;
  }

  /** The scene as it is drawn; null for none. */
  get scene(): Scene | null {
    void this.#changes;
    return this.#view.scene;
  }

  /** The placed things by their numbers. */
  get things(): ReadonlyMap<number, PlacedThing> {
    void this.#changes;
    return this.#view.things;
  }

  /** The same, for what reads only which things there are and of what types: it is not told of those that only moved. */
  get roster(): ReadonlyMap<number, PlacedThing> {
    void this.#cast;
    return this.#view.things;
  }

  /** Draws a map as it stands now, once the core has said what there is to draw; nothing for null. */
  show(wanted: Wanted | null): void {
    this.#wanted = wanted;
    if (this.#view.map !== (wanted?.map.info.path ?? "")) {
      // The map before is gone, but this one in another mode, or read again, shows until the new one is there.
      this.#view.clear();
      this.#changes++;
      this.#cast++;
    }
    this.#dropChanged(wanted);
    this.ready = this.#isTaken(wanted);
    if (wanted) this.#asking ??= this.#catchUp();
  }

  /** Ends once the edits made so far are drawn, or could not be. */
  async caughtUp(): Promise<void> {
    // The page learns of an edit before its answer, and shows it with the next tick.
    await tick();
    await this.#asking;
  }

  /** Has all of the map loaded anew once a file that the view has something of is another one, as after an import. */
  #dropChanged(wanted: Wanted | null): void {
    const taken = this.#taken;
    if (!wanted || !taken || !this.#isTaken(wanted)) return;
    const others = wanted.files.slice(taken.files);
    taken.files = wanted.files.length;
    if (!others.some((path) => this.#view.shows(path))) return;
    this.#taken = null;
    this.#read = null;
  }

  #isTaken(wanted: Wanted | null): boolean {
    return this.#taken?.info === wanted?.map.info && this.#taken?.mode === wanted?.mode;
  }

  async #catchUp(): Promise<void> {
    let done: Wanted | null = null;
    while (this.#wanted && this.#wanted !== done) {
      done = this.#wanted;
      let problem = "";
      try {
        await this.#take(done);
      } catch (error) {
        problem = errorText(error);
        // Whatever it was, the next edit takes the whole map again.
        this.#taken = null;
      }
      if (this.#wanted === done) this.problem = problem;
    }
    this.#asking = null;
  }

  async #take(wanted: Wanted): Promise<void> {
    const { map, mode, hour } = wanted;
    const { info, state } = map;
    const view = this.#view;
    // Another map may be open by the time an answer is there.
    const late = () => this.#wanted?.map.info !== info || this.#wanted.mode !== mode;
    const lightsAt = (at: number) => messages.lights({ mode, hour: at });
    const show = async (scene: Scene) => {
      const files = { number: scene.ground };
      const [ground, things, lights] = await Promise.all([
        bytes("terrain", "ground", files),
        bytes("terrain", "things", files),
        hour === noon ? null : lightsAt(hour),
      ]);
      if (late()) return false;
      view.show(info.path, scene, ground, readThings(things), info !== this.#read, lights);
      this.#read = info;
      this.graphics = view.graphics;
      this.scenes++;
      this.#cast++;
      return true;
    };

    let taken = this.#taken;
    if (!taken || !this.#isTaken(wanted)) {
      view.prepare(mode);
      const scene = await messages.scene({ mode });
      if (!(await show(scene))) return;
      const files = wanted.files.length;
      taken = { info, mode, number: scene.number, ...versions(state), hour, pathing: false, files };
      this.#taken = taken;
      this.ready = true;
      this.#changes++;
    }

    const now = versions(state);
    if (taken.terrain !== now.terrain) {
      const changes = await messages.changes({ since: taken.number, mode });
      if (changes.scene) {
        if (!(await show(changes.scene))) return;
        Object.assign(taken, { light: now.light, hour, pathing: false });
      } else if (late()) return;
      else if (changes.number !== taken.number) {
        const others = isAnotherCast(view.things, changes);
        view.change(changes);
        if (others) this.#cast++;
      }
      Object.assign(taken, { number: changes.number, terrain: now.terrain });
      this.#changes++;
    }
    if (taken.objects !== now.objects) {
      const things = await messages.things({ mode });
      if (late()) return;
      view.setThings(keepSame([...view.things.values()], thingsOf(things)));
      taken.objects = now.objects;
      this.#changes++;
      this.#cast++;
    }
    if (taken.light !== now.light || taken.hour !== hour) {
      const known = taken.light === now.light ? view.scene?.lights : undefined;
      const [day, lights] = await Promise.all([known ?? lightsAt(noon), lightsAt(hour)]);
      if (late()) return;
      view.light(day, lights);
      Object.assign(taken, { light: now.light, hour });
    }
    if (wanted.pathing && !taken.pathing) {
      const pathing = await bytes("terrain", "pathing", {});
      if (late()) return;
      view.setPathing(pathing);
      taken.pathing = true;
    }
  }
}

/** Whether things come, go or turn into another type with some changes. */
function isAnotherCast(
  before: ReadonlyMap<number, PlacedThing>,
  { gone, things }: TerrainChanges,
): boolean {
  if (gone.length > 0) return true;
  return things.some(({ number, typeId, name }) => {
    const was = before.get(number);
    return was?.typeId !== typeId || was.name !== name;
  });
}

/** The versions of the parts of a map it is drawn from. */
function versions({ parts }: OpenMap["state"]): Pick<Taken, "terrain" | "objects" | "light"> {
  const of = (part: string) => parts[part]?.version ?? 0;
  return { terrain: of("terrain"), objects: of("objects"), light: of("light") };
}
