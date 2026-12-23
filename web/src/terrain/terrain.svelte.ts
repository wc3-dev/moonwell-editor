import { untrack } from "svelte";
import {
  address,
  bytes,
  errorText,
  FromMap,
  type GraphicsMode,
  type PlacedThing,
  part,
  type Scene,
} from "../bridge/index.ts";
import { graphics, type Shell, t } from "../controls/index.ts";
import { allLayers, type Graphics, type Layers, MapView } from "../mapView/index.ts";
import { type Picked, picked } from "./picked.ts";

const messages = part("terrain");

type InMode = { mode: GraphicsMode };
/** What the ground, the water and the cliffs are drawn from: the scene, and its ground's bytes. */
type Land = { scene: Scene; ground: ArrayBuffer };

/** A short message over the map. */
export type Note = { text: string; warn: boolean };

/** What the terrain page shows: the map in its view, what of it to show, and what the mouse is on. */
export class TerrainEditor {
  readonly view: MapView;
  /** What the view shows, whatever map is open. */
  layers = $state.raw<Layers>(allLayers);
  /** Whether the minimap shows. */
  minimap = $state(true);
  hovered = $state.raw<Picked | null>(null);
  selected = $state.raw<Picked | null>(null);
  /** The ground at the view's corners. */
  seen = $state.raw<[number, number][]>([]);
  /** Goes up when the map looks another way from above. */
  pictures = $state(0);

  readonly #shell: Pick<Shell, "map">;
  readonly #lands: FromMap<InMode, Land>;
  readonly #things: FromMap<InMode, PlacedThing[]>;
  readonly #pathing: FromMap<Record<string, never>, ArrayBuffer>;
  /** Why the view could not draw what the core gave; "" when it could. */
  #failure = $state("");
  #graphics = $state<Graphics>("card");

  readonly #land = $derived.by(() => this.#lands.get({ mode: graphics.mode }));
  readonly #placed = $derived.by(() => this.#things.get({ mode: graphics.mode }));
  readonly #cells = $derived.by(() =>
    this.layers.pathing === "none" ? null : this.#pathing.get({}),
  );

  /** What there is to say about the drawing. */
  readonly notes: Note[] = $derived.by(() => {
    const { mode } = graphics;
    const error = this.#lands.problem({ mode }) || this.#things.problem({ mode }) || this.#failure;
    const notes: Note[] = [];
    if (error) notes.push({ text: t("terrain.failed", { error }), warn: true });
    else if (!this.#land || !this.#placed) notes.push({ text: t("terrain.loading"), warn: false });
    if (this.#graphics === "none") notes.push({ text: t("terrain.noWebGl"), warn: true });
    if (this.#graphics === "software") notes.push({ text: t("terrain.software"), warn: true });
    for (const text of this.#land?.scene.problems ?? []) notes.push({ text, warn: true });
    return notes;
  });

  /** The graphics mode the map is drawn in: the one chosen, or the one the game shows a map in that does not have that. */
  get mode(): GraphicsMode {
    return this.#land?.scene.mode ?? graphics.mode;
  }

  constructor(shell: Pick<Shell, "map">) {
    this.#shell = shell;
    this.#lands = new FromMap(shell, ["terrain"], readLand);
    this.#things = new FromMap(shell, ["terrain", "objects"], messages.things);
    this.#pathing = new FromMap(shell, ["terrain"], () => bytes("terrain", "pathing", {}));
    this.view = new MapView({
      file: (path, { mode, tileset }) => address("assets", "file", { path, mode, tileset }),
      moved: () => {
        this.seen = this.view.seen;
      },
      changed: () => {
        this.pictures++;
      },
    });
  }

  /** Keeps the view in step with the map and with what the user wants to see of it, while the page that calls it shows. */
  follow(): void {
    const { view } = this;
    $effect(() => {
      const map = this.#shell.map?.info.path ?? "";
      const [land, things] = [this.#land, this.#placed];
      untrack(() => this.#show(map, land, things));
    });
    $effect(() => {
      view.layers = this.layers;
    });
    $effect(() => {
      if (this.#land && this.#cells) view.setPathing(this.#cells);
    });
    $effect(() => {
      const things = [this.hovered?.thing, this.selected?.thing];
      view.highlight(things.filter((thing) => !!thing));
      view.mark(this.selected?.mark ?? null);
    });
  }

  /** What a point of the page is on. */
  under(at: { clientX: number; clientY: number }): Picked | null {
    const under = this.view.under(at);
    return under && picked(under);
  }

  /** Moves the view to what is chosen, else to what the mouse is over. */
  lookAtPicked(): void {
    const at = this.selected ?? this.hovered;
    const { camera } = this.view;
    if (!at) return;
    this.view.move({ ...camera, x: at.x, y: at.y, distance: Math.min(camera.distance, 900) });
  }

  #show(map: string, land: Land | null, things: PlacedThing[] | null): void {
    const { view } = this;
    if (!land || !things) {
      // Until the new one is there: the map before is gone, but this one in another mode still shows.
      if (view.map !== map) view.clear();
      return;
    }
    this.hovered = null;
    this.selected = null;
    try {
      view.show(map, land.scene, land.ground, things);
      this.#failure = "";
    } catch (error) {
      this.#failure = errorText(error);
    }
    this.#graphics = view.graphics;
  }
}

async function readLand({ mode }: InMode): Promise<Land> {
  const scene = await messages.scene({ mode });
  return { scene, ground: await bytes("terrain", "ground", { number: scene.ground }) };
}
