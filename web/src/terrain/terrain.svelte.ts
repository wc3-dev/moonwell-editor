import { untrack } from "svelte";
import {
  type CameraMark,
  changedFiles,
  type GraphicsMode,
  type MapInfo,
  type PlacedThing,
  readGameFile,
  type ThingKind,
} from "../bridge/index.ts";
import { inTurn, type Place, type Shell, sayWhy, t } from "../controls/index.ts";
import { allLayers, type Layers, MapView, type Mark, type View } from "../mapView/index.ts";
import { settings } from "../settings/index.ts";
import { Folding } from "../values/index.ts";
import { viewThrough } from "./aim.ts";
import { Card } from "./card.svelte.ts";
import { around } from "./change.ts";
import { areaAfter, areaRect, type Corners } from "./choosing.ts";
import { Chosen, type Held, type Some, someOf } from "./chosen.svelte.ts";
import { Clip } from "./clip.svelte.ts";
import { MapContents } from "./contents/contents.svelte.ts";
import { DrawnMap, type Wanted } from "./drawnMap.svelte.ts";
import { describe, describeThing } from "./found.ts";
import { GameMinimap } from "./gameMinimap.ts";
import { BrushHand } from "./hands/brush.svelte.ts";
import { Gizmo } from "./hands/gizmo.svelte.ts";
import { GroundHand } from "./hands/ground.ts";
import type { Hand } from "./hands/hand.ts";
import { MarksHand } from "./hands/marks.svelte.ts";
import { PasteHand } from "./hands/paste.ts";
import { PlaceHand } from "./hands/place.svelte.ts";
import { ThingsHand } from "./hands/things.svelte.ts";
import type { Kit } from "./kit.ts";
import { LightTool } from "./light/light.svelte.ts";
import { MarkActions } from "./markActions.ts";
import { Mouse } from "./mouse.svelte.ts";
import { Offers } from "./offers.svelte.ts";
import { Picks } from "./picks.ts";
import { Room } from "./room.ts";
import { Sight, usualSpeed } from "./sight.svelte.ts";
import { type TableKind, Tables } from "./tables.svelte.ts";
import { ThingActions } from "./thingActions.ts";
import { type ToolGroup, Tools } from "./tools.svelte.ts";
import { TypePictures } from "./typePictures.svelte.ts";

/** A short message over the map, and what the user can do about it. */
export type Note = { text: string; warn: boolean; action?: { name: string; run(): void } };

/** The dialogs of the page. */
export type TerrainDialog = "findReplace" | "heights";

const none: never[] = [];
const viewValues = ["x", "y", "z", "distance", "yaw", "pitch", "roll"] as const;
/** What of a camera the view through it goes by. */
const lookValues = ["x", "y", "z", "distance", "rotation", "angleOfAttack", "roll"] as const;
/** The layer that the regions and the cameras are in. */
const layerOf = { region: "regions", camera: "cameras" } as const;
const nothing: ReadonlySet<number> = new Set();
/** How long the sides of a texture are at most, by what the user chose; null for as long as they are in the files. */
const textureSides = { high: null, medium: 1024, low: 512 } as const;

/** The terrain page: the map in its view, the tools, what is chosen, and what of the map shows. */
export class TerrainEditor implements Kit {
  readonly view: MapView;
  readonly drawn: DrawnMap;
  readonly card = new Card();
  readonly tools: Tools;
  readonly offers: Offers;
  readonly chosen: Chosen;
  readonly clip = new Clip();
  readonly mouse: Mouse;
  /** What moves, turns and sizes the things chosen. */
  readonly gizmo: Gizmo;
  readonly things: ThingActions;
  readonly marks: MarkActions;
  readonly sight = new Sight();
  /** What the map has to pick from. */
  readonly contents = new MapContents(this);
  /** Whether the user asked for the filter of the contents, until it has the cursor. */
  asksFilter = $state(false);
  readonly tables = new Tables(this);
  readonly picks = new Picks(this);
  readonly gameMinimap: GameMinimap;
  /** The map's lights. */
  readonly light: LightTool;
  /** The pictures of the types that have no icon. */
  readonly typePictures: TypePictures;
  #layers = $state.raw<Layers>(allLayers);
  /** The grid and the pathing that showed last, for who shows them again. */
  #last: Pick<Layers, "grid" | "pathing"> = { grid: "large", pathing: "ground" };
  /** The numbers of the things that the user has hidden, until they show them again or open another map. */
  hidden = $state.raw(nothing);
  /** Whether the minimap shows. */
  minimap = $state(true);
  dialog = $state.raw<TerrainDialog | null>(null);
  /** Which sections of the inspector are open. */
  readonly folding = new Folding();
  /** Whether the user asks for the values of what is chosen, which may not be there yet to type in. */
  asksValues = $state(false);
  /** The ground at the view's corners. */
  seen = $state.raw<[number, number][]>([]);
  /** Goes up when the map looks another way from above. */
  pictures = $state(0);
  /** Where there is room on the map as it is drawn. */
  readonly room: Room = $derived.by(() => new Room(this.drawn.things.values()));

  readonly #shell: Shell;
  readonly #hands;
  readonly #marksHand: MarksHand;
  /** The camera that the view last looked through, and what the view was then; null before that. */
  #through = $state.raw<{ camera: CameraMark; view: View } | null>(null);
  /** The place on the map that the user is at, and the number of that map. */
  #at: { map: number | undefined; place: Place } | null = null;
  /** The map that what is chosen is of. */
  #map: MapInfo | null = null;
  /** Where the corners are by which the piece of the ground chosen goes. */
  #corners: Corners | null = null;

  constructor(shell: Shell) {
    this.#shell = shell;
    this.view = new MapView({
      read: readGameFile,
      moved: () => {
        this.seen = this.view.seen;
        this.mouse.viewMoved();
      },
      changed: () => {
        this.pictures++;
      },
      lost: (is) => {
        // The map before a change of mode still shows until the new one is there.
        const mode = settings.graphicsMode === "sd" ? "sd" : this.mode;
        if (!is) {
          this.card.isLost = false;
          this.drawn.cardBack();
        } else if (this.card.lose(mode)) {
          if (mode === "sd") this.view.rests = true;
          else settings.graphicsMode = "sd";
        }
      },
      touchpad: () => settings.cameraControls === "touchpad",
      flySpeed: () => this.sight.flySpeed,
      setFlySpeed: (speed) => {
        this.sight.flySpeed = speed;
        shell.say(t("terrain.flySpeed", { percent: Math.round((speed / usualSpeed) * 100) }));
      },
    });
    // A map most often opens as the program starts, and the core has yet to read it.
    this.view.prepare(settings.graphicsMode);
    this.drawn = new DrawnMap(
      this.view,
      (map) => this.#shell.map?.info === map && !this.#shell.opening,
    );
    this.tools = new Tools(() => this.offers.palette);
    this.offers = new Offers(shell, this.drawn, () => this.tools);
    this.chosen = new Chosen(this.drawn, this.shows, (kind) => this.layers[layerOf[kind]]);
    this.mouse = new Mouse(this.view, () => this.#hand);
    const marks = new MarksHand(this);
    this.#marksHand = marks;
    this.gizmo = new Gizmo(this, () => (this.choosesThings ? this.tools.gizmo : null), marks);
    this.typePictures = new TypePictures(shell);
    this.things = new ThingActions(this, shell.say);
    this.marks = new MarkActions(this);
    this.light = new LightTool(this, shell);
    this.gameMinimap = new GameMinimap(this, shell);
    const things = new ThingsHand(this, marks);
    const brush = new BrushHand(this, this.strengthen);
    this.#hands = {
      paste: new PasteHand(this, (how) => void this.things.arrange(how)),
      selectArea: new GroundHand(this),
      select: things,
      move: things,
      rotate: things,
      scale: things,
      place: new PlaceHand(this, things, () => this.offers.placeType),
      regions: marks,
      cameras: marks,
      // What it works on is on the shelf.
      light: { press: () => null },
      ground: brush,
      cliffs: brush,
      water: brush,
    } satisfies Record<string, Hand>;
  }

  /** What the left button does now. */
  readonly #hand: Hand = $derived.by(() => {
    if (this.clip.pasting) return this.#hands.paste;
    return this.#hands[this.tools.group];
  });

  /** What the view shows, whatever map is open. */
  get layers(): Layers {
    return this.#layers;
  }

  set layers(layers: Layers) {
    const { grid, pathing } = layers;
    this.#last = {
      grid: grid === "none" ? this.#last.grid : grid,
      pathing: pathing === "none" ? this.#last.pathing : pathing,
    };
    this.#layers = layers;
  }

  readonly showKinds = (some: readonly ThingKind[]): void => {
    const { kinds } = this.layers;
    if (some.every((kind) => kinds.has(kind))) return;
    this.layers = { ...this.layers, kinds: new Set([...kinds, ...some]) };
  };

  readonly showMarks = (kind: Mark["kind"]): void => {
    const layer = layerOf[kind];
    if (!this.layers[layer]) this.layers = { ...this.layers, [layer]: true };
  };

  readonly coming: Some = $derived.by(() => {
    const ghosts = this.mouse.landing?.ghosts ?? [];
    if (ghosts.length === 0) return this.chosen;
    const landing = new Map(ghosts.map((ghost) => [ghost.number, ghost]));
    return someOf(this.chosen.things.map((thing) => landing.get(thing.number) ?? thing));
  });

  /** Whether something the user works with stands otherwise on some ground, or not at all, which the pathing says. */
  readonly #asksPathing: boolean = $derived.by(() => {
    const placed = this.tools.group === "place" ? this.offers.placeType?.samples : null;
    const some = [this.chosen.things, this.clip.pasted?.things ?? none, placed ?? none];
    return some.some((things) =>
      things.some(({ limits }: PlacedThing) => limits?.bars || limits?.floats === "whereShipsGo"),
    );
  });

  /** Hides the grid or the pathing, or shows the one that showed last. */
  switchLast(layer: "grid" | "pathing"): void {
    const now = this.layers[layer];
    this.layers = { ...this.layers, [layer]: now === "none" ? this.#last[layer] : "none" };
  }

  /** Makes the brush stronger, or weaker below 0, and says how strong it is: the shelf may be folded away. */
  readonly strengthen = (by: number): void => {
    this.tools.strengthen(by);
    const percent = Math.round(this.tools.strength * 100);
    this.#shell.say(t("terrain.strengthIs", { percent }));
  };

  readonly shows = ({ kind, number }: PlacedThing): boolean =>
    this.layers.kinds.has(kind) && !this.hidden.has(number);

  /** Sends an edit and gives the core's answer. A refusal is shown in the status bar, and then there is none. */
  readonly send = async <Answer>(edit: () => Promise<Answer>): Promise<Answer | undefined> => {
    try {
      return await edit();
    } catch (error) {
      this.sayWhy(error);
      return undefined;
    }
  };

  /** Shows in the status bar why the core refused something. */
  readonly sayWhy = (error: unknown): void => sayWhy(this.#shell, error);

  readonly inTurn = <Done>(edit: (held: Held) => Promise<Done>): Promise<Done | undefined> => {
    const held = this.chosen.hold();
    const map = this.#map;
    return inTurn(async (waited) => {
      if (waited || this.drawn.isBehind) await this.drawn.caughtUp();
      return this.#map === map ? edit(held) : undefined;
    });
  };

  readonly edit = async (edit: () => Promise<unknown>): Promise<boolean> => {
    if ((await this.send(edit)) === undefined) return false;
    await this.drawn.caughtUp();
    return true;
  };

  /** What there is to say about the drawing. */
  readonly notes: Note[] = $derived.by(() => {
    const { graphics, problem, ready, scene } = this.drawn;
    const notes: Note[] = [];
    if (problem) notes.push({ text: t("terrain.failed", { error: problem }), warn: true });
    else if (!ready) notes.push({ text: t("terrain.loading"), warn: false });
    const { failed, isLost } = this.card;
    if (failed === "sd") {
      const action = { name: t("terrain.tryAgain"), run: this.tryAgain };
      notes.push({ text: t("terrain.cardGivenUp"), warn: true, action });
    } else if (isLost) notes.push({ text: t("terrain.cardLost"), warn: true });
    if (failed && failed !== "sd") {
      const mode = t(`graphics.${failed}`);
      notes.push({ text: t("terrain.cardFailed", { mode }), warn: true });
    }
    if (graphics === "none") notes.push({ text: t("terrain.noWebGl"), warn: true });
    if (graphics === "software") notes.push({ text: t("terrain.software"), warn: true });
    for (const text of scene?.problems ?? []) notes.push({ text, warn: true });
    return notes;
  });

  /** Has the map drawn again that was too much for the graphics card. */
  readonly tryAgain = (): void => {
    this.card.failed = null;
    this.view.rests = false;
  };

  /** The graphics mode the map is drawn in: the one chosen, or the one the game shows a map in that does not have that. */
  get mode(): GraphicsMode {
    return this.drawn.scene?.mode ?? settings.graphicsMode;
  }

  /** What the line at the foot of the map says: what is chosen on the map, else what is under the mouse. */
  readonly named: { text: string; owner: string } | null = $derived.by(() => {
    const { mark, regions, things } = this.chosen;
    const [thing, ...more] = things;
    if (more.length > 0) {
      return { text: t("terrain.chosenMany", { count: more.length + 1 }), owner: "" };
    }
    if (thing) return describeThing(thing);
    if (regions.length > 1) {
      return { text: t("terrain.regionsChosen", { count: regions.length }), owner: "" };
    }
    const found = mark ? ({ what: "mark", mark } as const) : this.mouse.over;
    return found && describe(found, this.drawn);
  });

  /** Puts the tools of a group in the user's hand, or the Select tool when they have them already. */
  toggle(group: ToolGroup): void {
    this.use(this.tools.group === group ? "select" : group);
  }

  readonly use = (group: ToolGroup): void => {
    this.tools.group = group;
    this.clip.stop();
    const { camera, regions } = this.chosen;
    const goesOn =
      this.tools.selects ||
      (group === "regions" && regions.length > 0) ||
      (group === "cameras" && camera !== null);
    if (!goesOn) this.chosen.mark = null;
    this.chosen.area = null;
    if (!goesOn && group !== "place") this.chosen.choose([]);
    this.light.choose(null);
    if (group === "light") this.showHour(this.sight.hour);
  };

  /** Shows the map at an hour of the day, and its light when that is hidden. */
  readonly showHour = (hour: number): void => {
    this.sight.hour = hour;
    if (!this.layers.lighting) this.layers = { ...this.layers, lighting: true };
  };

  /** The mouse's pointer over the map, by what the tools in hand do there; "" for the usual one. */
  get cursor(): string {
    return (this.mouse.drag ?? this.#hand).cursor ?? "";
  }

  /** Whether the tools in hand choose placed things, and nothing else has the mouse. */
  get choosesThings(): boolean {
    const { group, selects } = this.tools;
    return !this.clip.pasting && (group === "place" || selects);
  }

  /** Whether a click puts something on the map, and so chooses nothing that is there. */
  get places(): boolean {
    const { group, placing } = this.tools;
    return !this.clip.pasting && group === "place" && placing.typeId !== "";
  }

  /**
   * The region or camera that a click chooses where the mouse is; null for none, also where the tool in hand takes the thing that is
   * there. It can be another one than the mouse is over: a click takes a region by its border, also from a little outside.
   */
  get markUnder(): Mark | null {
    const { mouse } = this;
    const takesThing = mouse.over?.what === "thing" && this.choosesThings;
    return takesThing ? null : this.#marksHand.at(mouse.at);
  }

  /**
   * Goes one step back (mdlsvensson, 2026-12-26). What the mouse has goes first: what is pasted or dragged, and then the
   * type a click places or the point of a light. The Select tool comes after that, and then nothing chosen.
   */
  readonly letGo = (): void => {
    const { chosen, clip, light, mouse, tools } = this;
    if (clip.pasting || clip.isAsked) clip.stop();
    else if (mouse.drop() || light.isHeld) return;
    else if (light.chosen) light.choose(null);
    else if (tools.group === "place" && tools.placing.typeId) tools.placeType("");
    else if (tools.group !== "select") this.use("select");
    else {
      chosen.choose([]);
      chosen.area = null;
    }
  };

  /** Goes to the values of what is chosen, to type others. */
  readonly editValues = (): void => {
    this.asksValues = true;
    this.#shell.unfold("inspector");
  };

  /** Makes an item table or a random group, and goes to its name. */
  async addTable(kind: TableKind): Promise<void> {
    const number = await this.tables.add(kind);
    if (number === null) return;
    this.picks.table({ kind, number });
    this.editValues();
  }

  /** Has the user type what the contents are filtered by, and brings them back when they are folded away. */
  readonly filterContents = (): void => {
    this.#shell.unfold("contents");
    this.asksFilter = true;
  };

  /** Shows where in the contents the item tables or random groups are. */
  showTables(kind: TableKind): void {
    this.#shell.unfold("contents");
    this.contents.reveal(kind);
  }

  /** Takes what is chosen off the map. */
  readonly remove = (): void => {
    if (this.light.chosen) void this.light.remove();
    else if (this.tables.areChosen) this.tables.remove();
    else if (this.chosen.mark) this.marks.remove();
    else this.things.remove();
  };

  /** The map to draw as it stands now, and how. */
  get wanted(): Wanted | null {
    const { map } = this.#shell;
    const pathing = this.layers.pathing !== "none" || this.#asksPathing;
    const { hour } = this.sight;
    const files = changedFiles();
    return map && { map, mode: settings.graphicsMode, hour, pathing, files };
  }

  /** Whether the arrow keys move what is chosen: things, regions or a camera. */
  get nudges(): boolean {
    const { chosen, clip } = this;
    if (chosen.marks.length > 0) return !clip.pasting;
    return this.choosesThings && chosen.numbers.length > 0;
  }

  /**
   * Where the view is, as a place to go back to: it is as the user left it then, however they moved it there. They come to another
   * when it jumps to something, and when they fly, or go over the minimap, they stay at the same one.
   */
  readonly placeNow = (): Place => {
    const map = this.#shell.map?.id;
    if (!this.#at || this.#at.map !== map)
      this.#at = { map, place: this.#placeOf("", t("terrain.page")) };
    return this.#at.place;
  };

  /** How often the user has gone back to a place of the map by now. */
  returns = 0;

  #placeOf(key: string, name: string): Place {
    let back = () => {};
    return {
      key: `terrain:${key}`,
      name: () => name,
      note: "",
      leave: () => {
        back = this.view.remember();
      },
      show: () => {
        this.returns++;
        back();
      },
    };
  }

  /** Comes to another place, as the view is about to jump there. */
  #jump(key: string, name: string): void {
    const place = this.#placeOf(key, name);
    this.#shell.visit(place);
    this.#at = { map: this.#shell.map?.id, place };
  }

  /** Moves the view so far from the map that all of it shows. */
  readonly lookAtAll = (): void => {
    this.#jump("all", t("terrain.wholeMap"));
    this.view.frameMap();
  };

  /** Has the view show what the camera chosen sees, between the bars of the game's cinematics. */
  readonly lookThrough = (): void => {
    const { camera } = this.chosen;
    if (!camera) return;
    this.#jump(`through ${camera.number}`, camera.name);
    this.view.look(viewThrough(camera), camera.z);
    this.#through = { camera, view: this.view.camera };
  };

  /** Whether the view and the camera are still as they were when it last looked through one. */
  readonly looksThrough: boolean = $derived.by(() => {
    // It is another each time the camera moves.
    void this.seen;
    if (!this.#through) return false;
    const { camera, view } = this.#through;
    const now = this.drawn.scene?.cameras.find(({ number }) => number === camera.number);
    return (
      now !== undefined &&
      lookValues.every((value) => camera[value] === now[value]) &&
      viewValues.every((value) => view[value] === this.view.camera[value])
    );
  });

  /** Looks as the game's camera does, or through the camera chosen. */
  readonly snapCamera = (): void => {
    if (this.chosen.camera) this.lookThrough();
    else this.view.snap();
  };

  /** Moves the view over what is chosen, else under the mouse. */
  readonly look = (): void => {
    const { area, regions, camera, things } = this.chosen;
    const { scene } = this.drawn;
    const { over } = this.mouse;
    const under = over && describe(over, this.drawn);
    const corners = regions.flatMap(({ left, bottom, right, top }) => [
      { x: left, y: bottom },
      { x: right, y: top },
    ]);
    const [points = []] = [corners, camera ? [camera] : [], things].filter(
      ({ length }) => length > 0,
    );
    const rect =
      points.length > 0
        ? around(points)
        : area && scene
          ? areaRect(scene, area)
          : under && around([under]);
    if (!rect) return;
    this.#jump(Object.values(rect).join(" "), this.named?.text ?? t("terrain.page"));
    this.view.frame(rect);
  };

  /** Keeps the view in step with the map, while the component that calls it shows. */
  followMap(): void {
    const { drawn, view } = this;
    $effect(() => {
      const { wanted } = this;
      untrack(() => {
        const info = wanted?.map.info ?? null;
        if (info !== this.#map) this.#forget();
        this.#map = info;
        drawn.show(wanted);
      });
    });
    $effect(() => {
      const { scene } = drawn;
      untrack(() => {
        const { area } = this.chosen;
        // Columns and rows count from the lower left corner, which is another one when tiles came or went there.
        if (area && scene && this.#corners) {
          this.chosen.area = areaAfter(area, this.#corners, scene);
        }
        this.#corners = scene;
      });
    });
    $effect(() => {
      if (settings.graphicsMode !== "sd") this.tryAgain();
    });
    $effect(() => {
      view.textureSide = textureSides[settings.textureQuality];
    });
    $effect(() => {
      view.limited = this.sight.limited;
    });
    $effect(() => {
      view.locked = this.sight.locked;
    });
  }

  /** The same, and with what the user does with the tools: for the stage of its own page. */
  follow(): void {
    const { chosen, mouse, view } = this;
    this.followMap();
    this.light.follow();
    this.tables.follow();
    $effect(() => {
      view.layers = { ...this.layers, gridColor: this.sight.gridColor };
    });
    $effect(() => {
      // The first stroke has to know the tile or cliff type that it makes, also with the shelf folded away.
      if (this.tools.tool) void this.offers.palette;
    });
    $effect(() => view.hide(this.hidden));
    $effect(() => view.choose(chosen.numbers, this.gizmo.isThere));
    $effect(() => view.mark(chosen.marks));
    $effect(() => view.showGhosts(mouse.shows?.ghosts ?? this.#hand.ghosts ?? none));
    $effect(() => view.draft(mouse.shows?.regions ?? none));
    $effect(() => view.outline(mouse.drag?.outlines ?? this.#hand.outlines ?? none));
    $effect(() => () => {
      mouse.drop();
      mouse.left();
    });
  }

  /** Lets go of all that is of the map that was open. */
  #forget(): void {
    // Another may be less for the graphics card.
    if (this.card.failed === "sd") this.tryAgain();
    this.chosen.clear();
    this.#through = null;
    this.hidden = nothing;
    this.clip.stop();
    this.tables.forget();
    this.tools.forgetMap();
    this.light.forget();
    this.mouse.forget();
    this.dialog = null;
  }
}
