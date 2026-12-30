import {
  type Brush,
  type GroundTool,
  type Palette,
  type PasteParts,
  playerRules,
  type ThingKind,
  thingRules,
  toolRules,
} from "../bridge/index.ts";
import { settings } from "../settings/index.ts";
import type { GizmoMode } from "./gizmo.ts";
import {
  type BrushGroup,
  groundTools,
  groupTools,
  type OfferedShape,
  toolWith,
} from "./groundTools.ts";
import type { Standing } from "./placing.ts";

/**
 * The groups of tools in the toolbar. Some choose what is on the map already: `select` things, `move`, `rotate` and `scale` too,
 * with a gizmo on them, and `selectArea` a piece of the map with its ground and all that stands on it.
 */
export type ToolGroup =
  | BrushGroup
  | GizmoMode
  | "select"
  | "selectArea"
  | "place"
  | "regions"
  | "cameras"
  | "light";

/** What a click places: a type of a kind, and the player it belongs to. */
export type Placing = {
  kind: ThingKind;
  /** "" until one is chosen. */
  typeId: string;
  owner: number;
};

/** A brush as the user sets it. */
type Shaped = { shape: OfferedShape; size: number };

/** The groups with a gizmo on what is chosen. */
const gizmos: readonly string[] = ["move", "rotate", "scale"] satisfies GizmoMode[];

/** How strong the brush can be, and what it goes up by. */
export const strengths = { least: 0.25, most: 4, step: 0.25 };

/** The tool in hand, and how each one is set, which stays as it is while the editor runs. */
export class Tools {
  #group = $state.raw<ToolGroup>("select");
  #lastBrushes = $state.raw<BrushGroup>("ground");
  /** The tool last used of each group that has brushes. */
  #used = $state.raw<Record<BrushGroup, GroundTool>>({
    ground: "paint",
    cliffs: "cliffUp",
    water: "shallowWater",
  });

  /** Whether the tool in hand does the opposite, for who does not hold Ctrl. Another tool does what it is for. */
  turned = $state(false);

  shape = $state.raw<OfferedShape>("circle");
  size = $state(3);
  /** How strong a raise, a lower and noise are: 1 for World Editor's. */
  strength = $state(1);
  /** Whether the tools that can also give the ground the tile chosen. */
  alsoTile = $state(false);
  /** Whether the tools for cliffs leave the water. */
  keepWater = $state(false);
  #tile = $state("");
  /** The cliff type picked: its place in the map's list, and its id, by which it is found once the list is another; "" until one is. */
  #cliffType = $state.raw({ at: 0, id: "" });

  placing = $state.raw<Placing>({ kind: "unit", typeId: "", owner: 0 });
  standing = $state.raw<Standing>({
    facing: thingRules.facing,
    randomFacing: false,
    scaling: "all",
    scale: 1,
    variation: null,
  });
  /** The brush that doodads are placed with, whose size is 1 for one of them. */
  spread = $state.raw<Shaped>({ shape: "circle", size: 1 });

  /** Whether what is moved, turned, placed or pasted may come to stand in other things. */
  overlap = $state(false);
  /** The same as an edit says it, which without it means no. */
  readonly overlaps: { overlap?: true } = $derived(this.overlap ? { overlap: true } : {});

  /** What of a copy is put down. */
  parts = $state.raw<PasteParts>({
    tiles: true,
    heights: true,
    cliffs: true,
    water: true,
    things: true,
  });

  readonly #palette: () => Palette | null;

  /** @param palette The tiles and cliff types there are; null until they are known. */
  constructor(palette: () => Palette | null) {
    this.#palette = palette;
  }

  /** The group whose tools the user has in hand: the Select tool when no others are. */
  get group(): ToolGroup {
    return this.#group;
  }

  set group(group: ToolGroup) {
    if (group !== this.#group) this.turned = false;
    this.#group = group;
    this.#lastBrushes = this.brushes ?? this.#lastBrushes;
  }

  /** What the tool in hand does with a gizmo on what is chosen; null for one that has none. */
  get gizmo(): GizmoMode | null {
    return gizmos.includes(this.#group) ? (this.#group as GizmoMode) : null;
  }

  /** Whether the tool in hand is there to choose things: Select, and those with a gizmo on them. */
  get selects(): boolean {
    return this.#group === "select" || this.gizmo !== null;
  }

  /** The group in hand when it is one with brushes, else null. */
  readonly brushes: BrushGroup | null = $derived.by(() => {
    const { group } = this;
    return group in groupTools ? (group as BrushGroup) : null;
  });

  /** The group with brushes that was in hand last. */
  get lastBrushes(): BrushGroup {
    return this.#lastBrushes;
  }

  /** The tool for the ground in hand, as it is offered; null when the group has none. */
  readonly offered: GroundTool | null = $derived.by(() => this.brushes && this.#used[this.brushes]);

  /** What that does while no key is held. */
  readonly tool: GroundTool | null = $derived.by(
    () => this.offered && toolWith(this.offered, { ctrlKey: this.turned, shiftKey: false }),
  );

  /** Takes a tool of the group in hand, which keeps it for next time. */
  take(tool: GroundTool): void {
    this.turned = false;
    if (this.brushes) this.#used = { ...this.#used, [this.brushes]: tool };
  }

  /** The tile chosen, by its id: the map's first until another is; "" while they are not known. */
  readonly tile: string = $derived.by(() => {
    const tiles = this.#palette()?.tiles ?? [];
    const found = tiles.find(({ id }) => id === this.#tile) ?? tiles.find(({ inMap }) => inMap);
    return (found ?? tiles[0])?.id ?? "";
  });

  useTile(id: string): void {
    this.#tile = id;
  }

  /** The cliff type chosen, by its place in the map's list: the first until another is, and where the map does not list that. */
  readonly cliffType: number = $derived.by(() => {
    const cliffs = this.#palette()?.cliffs ?? [];
    const { at, id } = this.#cliffType;
    // A map can list one twice.
    return cliffs[at]?.id === id
      ? at
      : Math.max(
          cliffs.findIndex((type) => type.id === id),
          0,
        );
  });

  useCliffType(number: number): void {
    this.#cliffType = { at: number, id: this.#palette()?.cliffs[number]?.id ?? "" };
  }

  /** Whether the tool in hand gives the ground the tile chosen. */
  readonly paints: boolean = $derived.by(() => {
    const { tool } = this;
    if (tool === null) return false;
    return tool === "paint" || (this.alsoTile && groundTools[tool].tile === true);
  });

  /** Has a click place things of another kind. No type of it is chosen yet, but for a start location, which has only one. */
  placeKind(kind: ThingKind): void {
    const owner =
      kind === "startLocation" && this.placing.owner >= playerRules.neutralHostile
        ? 0
        : this.placing.owner;
    this.placeAnother({
      kind,
      typeId: kind === "startLocation" ? thingRules.startLocation : "",
      owner,
    });
  }

  /** Has a click place another type of the same kind. */
  placeType(typeId: string): void {
    this.placeAnother({ ...this.placing, typeId });
  }

  /** Has a click place something else, of which no variation is chosen yet. */
  placeAnother(placing: Placing): void {
    this.placing = placing;
    this.standing = { ...this.standing, variation: null };
  }

  /** Has a click place more of what a thing is. The player stays when it has none. */
  placeLike({ kind, typeId, owner }: Placing): void {
    this.placeAnother({ kind, typeId, owner: owner < 0 ? this.placing.owner : owner });
  }

  /** The brush for the ground. Its round one is a true circle, or by a setting World Editor's (mdlsvensson, 2026-12-27). */
  get brush(): Brush {
    const { shape, size, strength } = this;
    const isStepped = shape === "circle" && settings.worldEditorCircle;
    return { shape: isStepped ? "worldEditorCircle" : shape, size, strength };
  }

  /**
   * What a stroke with the tool in hand does with the keys held; null with none in hand, and until it is known which tile or cliff
   * type it is to make.
   */
  stroke(held: { ctrlKey: boolean; shiftKey: boolean }) {
    const { tool, brush, cliffType, keepWater } = this;
    const knows = this.brushes === "cliffs" ? this.#palette() !== null : !this.paints || this.tile;
    if (tool === null || !knows) return null;
    return {
      tool: toolWith(tool, held),
      brush,
      tile: this.paints ? this.tile : null,
      cliffType,
      keepWater,
    };
  }

  /** Whether the tools in hand have a brush: those for the ground, and those that place doodads. */
  get hasBrush(): boolean {
    const { kind } = this.placing;
    const places = this.group === "place" && (kind === "doodad" || kind === "destructable");
    return places || this.brushes !== null;
  }

  /** Gives the brush of the tools in hand another size or shape. */
  setBrush(change: Partial<Shaped>): void {
    if (this.group === "place") this.spread = { ...this.spread, ...change };
    else {
      this.shape = change.shape ?? this.shape;
      this.size = change.size ?? this.size;
    }
  }

  /** Makes the brush of the tools in hand larger, or smaller below 0, as far as it can be. */
  growBrush(by: number): void {
    const { size } = this.group === "place" ? this.spread : this;
    this.setBrush({ size: Math.max(1, Math.min(size + by, toolRules.largestBrush)) });
  }

  /** Whether the strength of the brush counts for the tool in hand. */
  get hasStrength(): boolean {
    return this.tool !== null && groundTools[this.tool].strength === true;
  }

  /** Makes the brush stronger by a quarter of World Editor's strength, or weaker below 0, as far as it can be. */
  strengthen(by: number): void {
    const { least, most, step } = strengths;
    this.strength = Math.max(least, Math.min(this.strength + by * step, most));
  }

  /** Lets go of what is another thing, or none, in another map: a type of the map's own. */
  forgetMap(): void {
    if (this.placing.kind !== "startLocation") this.placing = { ...this.placing, typeId: "" };
  }
}
