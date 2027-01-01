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
  imports: number;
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

  readonly #isOpen: (map: MapInfo) => boolean;

  /** @param isOpen Whether a map is the one that the core has in front: it says nothing of one behind that. */
  constructor(view: MapView, isOpen: (map: MapInfo) => boolean = () => true) {
    this.#view = view;
    this.#isOpen = isOpen;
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
    if (this.#view.map !== (wanted ? String(wanted.map.id) : "")) {
      // The map before is gone, but this one in another mode, read again or saved as another one shows until the new one is there.
      this.#view.clear();
      this.#changes++;
      this.#cast++;
    }
    this.#dropChanged(wanted);
    this.ready = this.#isTaken(wanted);
    if (wanted) this.#asking ??= this.#catchUp();
  }

  /**
   * The graphics card is back after it was lost. What could not be drawn for that is asked for again, as the card can go a moment before
   * the page is told. The browser may draw without the card from now on.
   */
  cardBack(): void {
    this.graphics = this.#view.graphics;
    if (this.#wanted && !this.#taken) this.show(this.#wanted);
  }

  /** Whether something that is wanted is not drawn yet. */
  get isBehind(): boolean {
    return this.#asking !== null;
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
        // What it was asked for another one tells nothing.
        if (this.#isLate(done)) continue;
        problem = errorText(error);
        // Whatever it was, the next edit takes the whole map again.
        this.#taken = null;
      }
      if (this.#wanted === done) this.problem = problem;
    }
    this.#asking = null;
  }

  // Has the view show what is wanted, one step after the other. Each says whether to go on: another map may be wanted by the
  // time an answer is there.
  async #take(wanted: Wanted): Promise<void> {
    const taken = this.#isTaken(wanted) ? this.#taken : await this.#takeWhole(wanted);
    if (!taken) return;
    if (!(await this.#takeLooks(wanted, taken))) return;
    if (!(await this.#takeEdits(wanted, taken))) return;
    if (!(await this.#takeObjects(wanted, taken))) return;
    if (!(await this.#takeLight(wanted, taken))) return;
    await this.#takePathing(wanted, taken);
  }

  #isLate({ map, mode }: Wanted): boolean {
    return (
      this.#wanted?.map.info !== map.info || this.#wanted.mode !== mode || !this.#isOpen(map.info)
    );
  }

  // The whole map; null when it came too late.
  async #takeWhole(wanted: Wanted): Promise<Taken | null> {
    const { map, mode, hour, files } = wanted;
    this.#view.prepare(mode);
    const scene = await messages.scene({ mode });
    if (!(await this.#showScene(wanted, scene))) return null;
    const drawn = { info: map.info, mode, hour, pathing: false, files: files.length };
    this.#taken = { ...drawn, number: scene.number, ...versions(map.state) };
    this.ready = true;
    this.#changes++;
    return this.#taken;
  }

  async #showScene(wanted: Wanted, scene: Scene): Promise<boolean> {
    const { mode, hour } = wanted;
    const { id, info } = wanted.map;
    const files = { number: scene.ground };
    const [ground, things, lights] = await Promise.all([
      bytes("terrain", "ground", files),
      bytes("terrain", "things", files),
      hour === noon ? null : messages.lights({ mode, hour }),
    ]);
    if (this.#isLate(wanted)) return false;
    this.#view.show(String(id), scene, ground, readThings(things), info !== this.#read, lights);
    this.#read = info;
    this.graphics = this.#view.graphics;
    this.scenes++;
    this.#cast++;
    return true;
  }

  /**
   * The scene again, when the core may have made it of other files: only it knows which it reads, such as the pathing textures. In
   * Classic the types of what is placed are in it too, as their shadows are a part of its ground.
   */
  async #takeLooks(wanted: Wanted, taken: Taken): Promise<boolean> {
    const now = versions(wanted.map.state);
    const hasShadows = this.#view.scene?.mode === "sd";
    const isSame = taken.imports === now.imports && (!hasShadows || taken.objects === now.objects);
    if (isSame) return true;
    const scene = await messages.scene({ mode: wanted.mode });
    if (!(await this.#showScene(wanted, scene))) return false;
    Object.assign(taken, { ...now, number: scene.number, hour: wanted.hour, pathing: false });
    this.#changes++;
    return true;
  }

  // What edits changed of the terrain and of what stands on it.
  async #takeEdits(wanted: Wanted, taken: Taken): Promise<boolean> {
    const now = versions(wanted.map.state);
    if (taken.terrain === now.terrain) return true;
    const changes = await messages.changes({ since: taken.number, mode: wanted.mode });
    if (changes.scene) {
      if (!(await this.#showScene(wanted, changes.scene))) return false;
      Object.assign(taken, { light: now.light, hour: wanted.hour, pathing: false });
    } else if (this.#isLate(wanted)) return false;
    else if (changes.number !== taken.number) {
      const others = isAnotherCast(this.#view.things, changes);
      this.#view.change(changes);
      if (others) this.#cast++;
    }
    Object.assign(taken, { number: changes.number, terrain: now.terrain });
    this.#changes++;
    return true;
  }

  // How things look by their types, which edits of the objects change.
  async #takeObjects(wanted: Wanted, taken: Taken): Promise<boolean> {
    const { objects } = versions(wanted.map.state);
    if (taken.objects === objects) return true;
    const things = await messages.things({ mode: wanted.mode });
    if (this.#isLate(wanted)) return false;
    this.#view.setThings(keepSame([...this.#view.things.values()], thingsOf(things)));
    taken.objects = objects;
    this.#changes++;
    this.#cast++;
    return true;
  }

  async #takeLight(wanted: Wanted, taken: Taken): Promise<boolean> {
    const { mode, hour } = wanted;
    const { light } = versions(wanted.map.state);
    if (taken.light === light && taken.hour === hour) return true;
    const known = taken.light === light ? this.#view.scene?.lights : undefined;
    const [day, lights] = await Promise.all([
      known ?? messages.lights({ mode, hour: noon }),
      messages.lights({ mode, hour }),
    ]);
    if (this.#isLate(wanted)) return false;
    this.#view.light(day, lights);
    Object.assign(taken, { light, hour });
    return true;
  }

  async #takePathing(wanted: Wanted, taken: Taken): Promise<void> {
    if (!wanted.pathing || taken.pathing) return;
    const pathing = await bytes("terrain", "pathing", {});
    if (this.#isLate(wanted)) return;
    this.#view.setPathing(pathing);
    taken.pathing = true;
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
function versions({
  parts,
}: OpenMap["state"]): Pick<Taken, "terrain" | "objects" | "light" | "imports"> {
  const of = (part: string) => parts[part]?.version ?? 0;
  return {
    terrain: of("terrain"),
    objects: of("objects"),
    light: of("light"),
    imports: of("imports"),
  };
}
