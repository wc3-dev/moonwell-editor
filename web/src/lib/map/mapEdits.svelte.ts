/**
 * The map view's edits: the scene it draws, kept in step with the app. Each change goes to the app, which answers with
 * what to draw again; an undo or redo made elsewhere is caught up with. It also holds the brush stroke under way, and
 * chooses placed things, regions and cameras by their numbers, which move when the app's list does.
 */
import { untrack } from "svelte";
import {
  mapScene,
  terrainCliffs,
  terrainMarks,
  terrainStroke,
  terrainStrokeEnd,
  terrainThings,
  terrainUndone,
  terrainUrl,
} from "../api.ts";
import type {
  GroundTool,
  TerrainUndone,
  ThingChange,
  ThingsChange,
  WholeChange,
} from "../bridge.gen.ts";
import { errorText } from "../errors.ts";
import { t } from "../text.ts";
import type { MapRenderer } from "./gl/renderer.ts";
import { type MapSceneView, patchTerrain, readTerrain, type Terrain } from "./scene.ts";
import { foundAgain } from "./selecting.ts";
import { chosen, repeats, strokeTool, takesTile, terrainTools } from "./terrainTools.svelte.ts";

/** What the edits need of the view. */
export type EditsView = {
  /** The graphics mode the map is drawn in. */
  mode: () => string;
  /** The session's terrain version (SessionState.terrainVersion). */
  version: () => number;
  /** Runs an edit after those asked before it, so a save or close asked after it waits for it. */
  queued: <T>(run: () => Promise<T>) => Promise<T>;
  /** Where the camera looks, so what is near it loads first. */
  near: () => [number, number];
  /** Reads the whole scene again (the map's list of tiles, or its size, changed). */
  reload: () => void;
};

/** A brush stroke under way: the points not sent yet, whether a step is on its way, and whether the button is up. */
type Stroke = {
  tool: GroundTool;
  pending: [number, number][];
  first: boolean;
  busy: boolean;
  ended: boolean;
  last: [number, number];
  repeat: number;
  reload: boolean;
  /** The stroke holds the edit queue from its first step to its end: `ready` once it has it, `release` lets it go. */
  ready: Promise<void>;
  release: () => void;
  done: boolean;
};

/** The bytes a base64 text holds. */
export function bytesOf(base64: string): Uint8Array<ArrayBuffer> {
  return Uint8Array.from(atob(base64), (c) => c.charCodeAt(0));
}

export class MapEdits {
  /** Why the last change was refused, until the next one. */
  refused = $state("");
  /** Goes up with each change drawn, for what is worked out from the whole map (the pathing, the minimap). */
  changes = $state(0);
  scene = $state.raw<MapSceneView | null>(null);
  renderer = $state.raw<MapRenderer | null>(null);
  terrain: Terrain | null = null;

  /** The terrain version the view draws: the session's when read, plus each change here. */
  #drawnVersion = 0;
  /** A change on its way to the app: the view waits for it before reading the version. */
  #busy = false;
  #stroke: Stroke | null = null;
  /** What a change that made the whole scene be read again had chosen. */
  #chooseNext: number[] | null = null;

  constructor(private readonly view: EditsView) {}

  /** Reads the scene and its terrain; null when `signal` aborted it. A map without terrain has none. */
  async read(
    mode: string,
    signal: AbortSignal,
  ): Promise<{ scene: MapSceneView; terrain: Terrain | null } | null> {
    this.#drawnVersion = untrack(this.view.version);
    const scene = await mapScene(mode);
    if (signal.aborted) return null;
    if (scene.columns === 0) return { scene, terrain: null };
    const response = await fetch(terrainUrl(mode), { signal });
    if (!response.ok) throw new Error(t("mapView.noTerrain"));
    const terrain = readTerrain(await response.arrayBuffer(), scene.left, scene.bottom);
    return signal.aborted ? null : { scene, terrain };
  }

  // Choosing.

  /** Chooses the placed things numbered `numbers`: the dock shows them, and the view rings them. */
  choose(numbers: readonly number[]): void {
    const things = this.scene?.things ?? [];
    chosen.things = numbers.map((number) => things[number - 1]).filter((thing) => !!thing);
  }

  /** Chooses region or camera `number` (0 for none): the dock shows it, and the view draws it white. */
  chooseMark(kind: "region" | "camera", number: number): void {
    const region = kind === "region" ? this.scene?.regions[number - 1] : undefined;
    const camera = kind === "camera" ? this.scene?.cameras[number - 1] : undefined;
    terrainTools.mark = region
      ? { kind: "region", number, region }
      : camera
        ? { kind: "camera", number, camera }
        : null;
  }

  /** Finds what was chosen in a scene read again. */
  chooseAgain(): void {
    this.choose(this.#chooseNext ?? foundAgain(chosen.things, this.scene?.things ?? []));
    this.#chooseNext = null;
    const { mark } = terrainTools;
    if (mark) this.chooseMark(mark.kind, mark.number);
  }

  // Changes.

  /** Whether the session's terrain moved on without a change here (an undo or redo). */
  isBehind(version: number): boolean {
    return version !== this.#drawnVersion && !this.#stroke && !this.#busy;
  }

  /** Whether a change is on its way to the app. */
  get busy(): boolean {
    return this.#busy;
  }

  /** Redraws what the undos and redos since the view last asked changed. */
  async catchUp(): Promise<void> {
    if (!this.renderer || !this.terrain || !this.scene) {
      this.#drawnVersion = untrack(this.view.version);
      this.view.reload();
      return;
    }
    this.#busy = true;
    try {
      if (!(await this.#draw(await terrainUndone(this.view.mode())))) return;
    } catch {
      this.view.reload();
      return;
    } finally {
      this.#busy = false;
    }
    this.#again();
  }

  /** Sends a change to placed things, draws the app's list again and chooses those it names; why not, or "". */
  things(change: () => Promise<ThingsChange>): Promise<string> {
    return this.#send(async () => {
      const result = await this.view.queued(change);
      this.#drawnVersion = result.version;
      await this.#readThings();
      this.choose(result.numbers);
    });
  }

  /** Sends a change to a region or camera, draws them again and chooses the one it names; why not, or "". */
  mark(kind: "region" | "camera", change: () => Promise<ThingChange>): Promise<string> {
    return this.#send(async () => {
      const result = await this.view.queued(change);
      this.#drawnVersion = result.version;
      await this.#readMarks();
      this.chooseMark(kind, result.number);
    });
  }

  /** Sends a change to the whole terrain, or a paste; gives what it changed, or why it was refused. */
  async whole(change: () => Promise<WholeChange>): Promise<WholeChange | string> {
    let result: WholeChange | null = null;
    const refused = await this.#send(async () => {
      result = await this.view.queued(change);
      this.#chooseNext = result.numbers.length > 0 ? result.numbers : null;
      if (await this.#draw(result.redraw)) this.chooseAgain();
    });
    return result && !refused ? result : refused;
  }

  async #send(change: () => Promise<void>): Promise<string> {
    if (!this.renderer || !this.scene) return t("mapView.loading");
    this.#busy = true;
    this.refused = "";
    try {
      await change();
      this.changes++;
    } catch (error) {
      this.refused = errorText(error);
    } finally {
      this.#busy = false;
    }
    this.#again();
    return this.refused;
  }

  // An undo or redo that came while a change was on its way.
  #again(): void {
    if (untrack(this.view.version) !== this.#drawnVersion) void this.catchUp();
  }

  // Draws a change the app describes; false when the whole scene is read again instead.
  async #draw(change: TerrainUndone): Promise<boolean> {
    this.#drawnVersion = change.version;
    const { ground } = change;
    if (ground.tiles) {
      this.view.reload();
      return false;
    }
    if (ground.columns > 0 && this.terrain) {
      patchTerrain(this.terrain, bytesOf(ground.bytes).buffer);
      this.renderer?.terrainChanged();
    }
    if (ground.cliffs) await this.#readCliffs();
    if (change.things) {
      const were = chosen.things;
      const count = this.scene?.things.length;
      await this.#readThings();
      this.choose(foundAgain(were, this.scene?.things ?? [], count));
    }
    if (change.marks) {
      await this.#readMarks();
      const { mark } = terrainTools;
      if (mark) this.chooseMark(mark.kind, mark.number);
    }
    this.changes++;
    return true;
  }

  async #readCliffs(): Promise<void> {
    this.renderer?.setCliffs(await terrainCliffs(this.view.mode()), this.view.near());
  }

  async #readThings(): Promise<void> {
    const things = await terrainThings(this.view.mode());
    if (this.scene) this.scene = { ...this.scene, things };
    this.renderer?.setThings(things, this.view.near());
  }

  async #readMarks(): Promise<void> {
    const { regions, cameras } = await terrainMarks();
    if (this.scene) this.scene = { ...this.scene, regions, cameras };
    this.renderer?.setMarks(regions, cameras);
  }

  // The brush.

  /** Whether a stroke is under way whose button is still down. */
  get stroking(): boolean {
    return this.#stroke !== null && !this.#stroke.ended;
  }

  /** Starts a stroke at `at`; `turned` turns the tool round (Shift). */
  startStroke(at: [number, number], turned: boolean): void {
    this.refused = "";
    const tool = strokeTool(terrainTools.tool, turned);
    const begun: Stroke = {
      tool,
      pending: [at],
      first: true,
      busy: false,
      ended: false,
      last: at,
      repeat: 0,
      reload: false,
      ready: Promise.resolve(),
      release: () => {},
      done: false,
    };
    begun.ready = new Promise((started) => {
      void this.view.queued(() => {
        started();
        return new Promise<void>((done) => {
          begun.release = done;
          if (begun.done) done();
        });
      });
    });
    if (repeats(tool)) {
      begun.repeat = window.setInterval(() => {
        if (begun.ended) return;
        begun.pending.push(begun.last);
        void this.#sendStroke(begun);
      }, 100);
    }
    this.#stroke = begun;
    void this.#sendStroke(begun);
  }

  /** Takes the stroke to `at`: a point every quarter of the brush, at least every 32 game units. */
  strokeTo(at: [number, number]): void {
    const stroke = this.#stroke;
    if (!stroke || stroke.ended) return;
    const [x, y] = stroke.last;
    if (Math.hypot(at[0] - x, at[1] - y) < Math.max(32, terrainTools.size * 32)) return;
    stroke.pending.push(at);
    stroke.last = at;
    void this.#sendStroke(stroke);
  }

  /** The button is up (or the pointer gone): the stroke ends once the points gathered are sent. */
  finishStroke(): void {
    const stroke = this.#stroke;
    if (!stroke || stroke.ended) return;
    stroke.ended = true;
    void this.#sendStroke(stroke);
  }

  /** The view goes: a stroke's repeat stops, and the edit queue is let go. */
  stop(): void {
    if (!this.#stroke) return;
    window.clearInterval(this.#stroke.repeat);
    this.#stroke.done = true;
    this.#stroke.release();
  }

  // Sends the points gathered, unless a step is on its way; ends the stroke once the button is up and all are sent.
  async #sendStroke(stroke: Stroke): Promise<void> {
    if (stroke.busy) return;
    if (stroke.pending.length === 0) {
      if (stroke.ended) await this.#endStroke(stroke);
      return;
    }
    const points = stroke.pending;
    stroke.pending = [];
    stroke.busy = true;
    try {
      await stroke.ready;
      const paints = stroke.tool === "Paint" || (terrainTools.alsoTile && takesTile(stroke.tool));
      const change = await terrainStroke({
        tool: stroke.tool,
        points,
        shape: terrainTools.shape,
        size: terrainTools.size,
        strength: terrainTools.strength,
        tile: paints ? terrainTools.tile : null,
        cliffType: terrainTools.cliffType,
        keepWater: terrainTools.keepWater,
        first: stroke.first,
        mode: this.view.mode(),
      });
      stroke.first = false;
      if (change.columns > 0 && this.terrain && this.renderer) {
        patchTerrain(this.terrain, bytesOf(change.bytes).buffer);
        this.renderer.terrainChanged();
        this.#drawnVersion++;
      }
      stroke.reload ||= change.tiles;
      // The cliff models with each step, so the ground they hide never shows as a hole.
      if (change.cliffs && !stroke.reload) await this.#readCliffs();
    } catch (error) {
      this.refused = errorText(error);
      stroke.pending = [];
      stroke.ended = true;
    } finally {
      stroke.busy = false;
    }
    await this.#sendStroke(stroke);
  }

  async #endStroke(stroke: Stroke): Promise<void> {
    window.clearInterval(stroke.repeat);
    if (this.#stroke === stroke) this.#stroke = null;
    try {
      const { rises } = await terrainStrokeEnd();
      if (rises.length > 0 && !stroke.reload) this.#rise(rises);
    } catch (error) {
      this.refused = errorText(error);
    }
    stroke.done = true;
    stroke.release();
    if (stroke.reload) this.view.reload();
    this.changes++;
  }

  // The things on the ground a stroke moved went up or down with it.
  #rise(rises: readonly { number: number; by: number }[]): void {
    if (!this.scene || !this.renderer) return;
    const things = [...this.scene.things];
    for (const { number, by } of rises) {
      const thing = things[number - 1];
      if (thing) things[number - 1] = { ...thing, z: thing.z + by };
    }
    this.scene = { ...this.scene, things };
    this.renderer.setThings(things, this.view.near());
    this.choose(chosen.things.map((thing) => thing.number));
  }
}
