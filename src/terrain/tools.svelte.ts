import {
  type Brush,
  type BrushShape,
  type GroundTool,
  type Palette,
  type PasteParts,
  playerRules,
  type ThingKind,
  thingRules,
  toolRules,
} from "../bridge/index.ts";
import { type BrushGroup, groundTools, groupTools } from "./groundTools.ts";
import type { Standing } from "./placing.ts";

/**
 * The groups of tools in the toolbar. Two choose what is on the map already: `select` things, and `selectArea` a piece of the
 * map with its ground and all that stands on it.
 */
export type ToolGroup =
  | BrushGroup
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

/** The tool in hand, and how each one is set, which stays as it is while the editor runs. */
export class Tools {
  /** The group whose tools the user has in hand: the Select tool when no others are. */
  group = $state.raw<ToolGroup>("select");
  /** The tool last used of each group that has brushes. */
  #used = $state.raw<Record<BrushGroup, GroundTool>>({
    ground: "paint",
    cliffs: "cliffUp",
    water: "shallowWater",
  });

  shape = $state.raw<BrushShape>("circle");
  size = $state(3);
  /** How strong a raise, a lower and noise are: 1 for World Editor's. */
  strength = $state(1);
  /** Whether the tools that can also give the ground the tile chosen. */
  alsoTile = $state(false);
  /** Whether the tools for cliffs leave the water. */
  keepWater = $state(false);
  #tile = $state("");
  #cliffType = $state(0);

  placing = $state.raw<Placing>({ kind: "unit", typeId: "", owner: 0 });
  standing = $state.raw<Standing>({
    facing: thingRules.facing,
    randomFacing: false,
    scaling: "all",
    scale: 1,
    variation: null,
  });
  /** The brush that doodads are placed with, whose size is 1 for one of them. */
  spread = $state.raw<Pick<Brush, "shape" | "size">>({ shape: "circle", size: 1 });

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

  /** The group in hand when it is one with brushes, else null. */
  readonly brushes: BrushGroup | null = $derived.by(() => {
    const { group } = this;
    return group in groupTools ? (group as BrushGroup) : null;
  });

  /** The group with brushes that comes after the one in hand; the first of them when that has none. */
  get nextBrushes(): BrushGroup {
    const all = Object.keys(groupTools) as BrushGroup[];
    const at = this.brushes === null ? -1 : all.indexOf(this.brushes);
    return all[at + 1] ?? "ground";
  }

  /** The tool for the ground in hand; null when the group has none. */
  readonly tool: GroundTool | null = $derived.by(() => this.brushes && this.#used[this.brushes]);

  /** Takes a tool of the group in hand, which keeps it for next time. */
  take(tool: GroundTool): void {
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

  /** The cliff type chosen, by its place in the map's list. */
  readonly cliffType: number = $derived.by(() =>
    this.#cliffType < (this.#palette()?.cliffs.length ?? 0) ? this.#cliffType : 0,
  );

  useCliffType(number: number): void {
    this.#cliffType = number;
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

  /** What a stroke with the tool in hand does, turned round when Shift is held; null with none in hand. */
  stroke(withShift: boolean) {
    const { tool, shape, size, strength, cliffType, keepWater } = this;
    if (tool === null) return null;
    return {
      tool: (withShift && groundTools[tool].withShift) || tool,
      brush: { shape, size, strength },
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
  setBrush(change: Partial<Pick<Brush, "shape" | "size">>): void {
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

  /** Lets go of what is another thing, or none, in another map: a type of the map's own. */
  forgetMap(): void {
    if (this.placing.kind !== "startLocation") this.placing = { ...this.placing, typeId: "" };
  }
}
