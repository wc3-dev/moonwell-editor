import { untrack } from "svelte";
import {
  changedFiles,
  errorText,
  type GraphicsMode,
  type MapInfo,
  part,
  readGameFile,
  type ThingKind,
  toText,
} from "../bridge/index.ts";
import { type Shell, t } from "../controls/index.ts";
import { allLayers, type Layers, MapView, type Mark } from "../mapView/index.ts";
import { settings } from "../settings/index.ts";
import { around } from "./change.ts";
import { Chosen } from "./chosen.svelte.ts";
import { Clip } from "./clip.svelte.ts";
import { MapContents } from "./contents/contents.svelte.ts";
import { DrawnMap } from "./drawnMap.svelte.ts";
import { describe, describeThing } from "./found.ts";
import { BrushHand } from "./hands/brush.ts";
import { Gizmo } from "./hands/gizmo.svelte.ts";
import { GroundHand } from "./hands/ground.ts";
import type { Hand } from "./hands/hand.ts";
import { LookHand } from "./hands/look.ts";
import { MarksHand } from "./hands/marks.svelte.ts";
import { PasteHand } from "./hands/paste.ts";
import { PlaceHand } from "./hands/place.svelte.ts";
import { ThingsHand } from "./hands/things.svelte.ts";
import type { Kit } from "./kit.ts";
import { LightTool } from "./light/light.svelte.ts";
import { MarkActions } from "./markActions.ts";
import { gamePicture } from "./minimap.ts";
import { Mouse } from "./mouse.svelte.ts";
import { Offers } from "./offers.svelte.ts";
import { Pointing } from "./pointing.svelte.ts";
import { Room } from "./room.ts";
import { Sight } from "./sight.svelte.ts";
import { type TableKind, type TableMark, Tables } from "./tables.svelte.ts";
import { ThingActions } from "./thingActions.ts";
import { type ToolGroup, Tools } from "./tools.svelte.ts";
import { TypePictures } from "./typePictures.svelte.ts";

const messages = part("terrain");

/** A short message over the map. */
export type Note = { text: string; warn: boolean };

/** The dialogs of the page. */
export type TerrainDialog = "bounds" | "tileset" | "findReplace" | "heights";

const none: never[] = [];

/** The terrain page: the map in its view, the tools, what is chosen, and what of the map shows. */
export class TerrainEditor implements Kit {
  readonly view: MapView;
  readonly drawn: DrawnMap;
  readonly tools: Tools;
  readonly offers: Offers;
  readonly chosen: Chosen;
  readonly clip = new Clip();
  readonly mouse: Mouse;
  /** What moves and turns the things chosen. */
  readonly gizmo: Gizmo;
  /** What another page has the user point at. */
  readonly pointing = new Pointing();
  readonly things: ThingActions;
  readonly marks: MarkActions;
  readonly sight = new Sight();
  /** What the map has to pick from. */
  readonly contents = new MapContents(this);
  readonly tables = new Tables(this);
  /** The map's lights. */
  readonly light: LightTool;
  /** The pictures of the types that have no icon. */
  readonly typePictures: TypePictures;
  /** What the view shows, whatever map is open. */
  layers = $state.raw<Layers>(allLayers);
  /** Whether the minimap shows. */
  minimap = $state(true);
  dialog = $state.raw<TerrainDialog | null>(null);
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
  /** The map that what is chosen is of. */
  #map: MapInfo | null = null;
  /** The thing that `lookAlong` was at last. */
  #lookedAt = 0;

  constructor(shell: Shell) {
    this.#shell = shell;
    this.view = new MapView({
      read: readGameFile,
      moved: () => {
        this.seen = this.view.seen;
      },
      changed: () => {
        this.pictures++;
      },
      touchpad: () => settings.cameraControls === "touchpad",
    });
    // A map most often opens as the program starts, and the core has yet to read it.
    this.view.prepare(settings.graphicsMode);
    this.drawn = new DrawnMap(this.view);
    this.tools = new Tools(() => this.offers.palette);
    this.offers = new Offers(shell, this.drawn, () => this.tools);
    this.chosen = new Chosen(this.drawn, () => this.layers.kinds);
    this.mouse = new Mouse(
      this.view,
      () => this.#hand,
      () => this.pointing.what,
    );
    // Not while a click places more, which the gizmo would take.
    const places = () => this.tools.group === "place" && this.offers.placeType !== null;
    this.gizmo = new Gizmo(this, () => this.sight.gizmo && this.choosesThings && !places());
    this.typePictures = new TypePictures(shell);
    this.things = new ThingActions(this, shell.say);
    this.marks = new MarkActions(this);
    this.light = new LightTool(this, shell);
    const things = new ThingsHand(this);
    const marks = new MarksHand(this);
    const brush = new BrushHand(this);
    this.#hands = {
      point: new LookHand(
        this,
        (found) => found && this.pointing.take(found, this.drawn),
        () => this.pointing.what,
      ),
      paste: new PasteHand(this),
      selectArea: new GroundHand(this),
      select: things,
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
    if (this.pointing.what) return this.#hands.point;
    if (this.clip.pasting) return this.#hands.paste;
    return this.#hands[this.tools.group];
  });

  /** Sends an edit and gives the core's answer. A refusal is shown in the status bar, and then there is none. */
  readonly send = async <Answer>(edit: () => Promise<Answer>): Promise<Answer | undefined> => {
    try {
      return await edit();
    } catch (error) {
      this.#shell.say(errorText(error), { warn: true });
      return undefined;
    }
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
    if (graphics === "none") notes.push({ text: t("terrain.noWebGl"), warn: true });
    if (graphics === "software") notes.push({ text: t("terrain.software"), warn: true });
    for (const text of scene?.problems ?? []) notes.push({ text, warn: true });
    return notes;
  });

  /** The graphics mode the map is drawn in: the one chosen, or the one the game shows a map in that does not have that. */
  get mode(): GraphicsMode {
    return this.drawn.scene?.mode ?? settings.graphicsMode;
  }

  /** What the line at the foot of the map says: what is chosen, else under the mouse. */
  readonly named: { text: string; owner: string } | null = $derived.by(() => {
    const [thing, ...more] = this.chosen.things;
    if (more.length > 0) {
      return { text: t("terrain.chosenMany", { count: more.length + 1 }), owner: "" };
    }
    if (thing) return describeThing(thing);
    const { over } = this.mouse;
    return over && describe(over, this.drawn);
  });

  /** Puts the tools of a group in the user's hand, or the Select tool when they have them already. */
  toggle(group: ToolGroup): void {
    this.use(this.tools.group === group ? "select" : group);
  }

  readonly use = (group: ToolGroup): void => {
    this.tools.group = group;
    this.clip.stop();
    this.chosen.mark = null;
    this.chosen.area = null;
    if (group !== "select" && group !== "place") this.chosen.choose([]);
    this.light.choose(null);
    if (group === "light") this.showHour(this.sight.hour);
  };

  /** Shows the map at an hour of the day, and its light when that is hidden. */
  readonly showHour = (hour: number): void => {
    this.sight.hour = hour;
    if (!this.layers.lighting) this.layers = { ...this.layers, lighting: true };
  };

  /** Has the next click place a thing of a kind. The type chosen stays when it is of that kind. */
  place(kind: ThingKind): void {
    this.use("place");
    if (this.tools.placing.kind !== kind) this.tools.placeKind(kind);
  }

  /** The mouse's pointer over the map, by what the tools in hand do there; "" for the usual one. */
  get cursor(): string {
    return (this.mouse.drag ?? this.#hand).cursor ?? "";
  }

  /** Whether the tools in hand choose placed things, and nothing else has the mouse. */
  get choosesThings(): boolean {
    const { group } = this.tools;
    const free = !this.clip.pasting && !this.pointing.what;
    return free && (group === "place" || group === "select");
  }

  /**
   * Goes one step back (mdlsvensson, 2026-12-26). What the mouse has goes first: what is asked for, pasted, dragged, and then the
   * type a click places or the point of a light. The Select tool comes after that, and then nothing chosen.
   */
  readonly letGo = (): void => {
    const { chosen, clip, light, mouse, pointing, tools } = this;
    if (pointing.what) pointing.giveUp();
    else if (clip.pasting) clip.stop();
    else if (mouse.drop() || light.isHeld) return;
    else if (light.chosen) light.choose(null);
    else if (tools.group === "place" && tools.placing.typeId) tools.placeType("");
    else if (tools.group !== "select") this.use("select");
    else {
      chosen.choose([]);
      chosen.area = null;
    }
  };

  /** Chooses things picked from a list, with tools that can move them, and shows their kinds when those are hidden. */
  pickThings(numbers: readonly number[]): void {
    const { chosen, drawn, pointing, tools } = this;
    const things = numbers.flatMap((number) => drawn.things.get(number) ?? []);
    const [first] = things;
    if (pointing.what) {
      if (first?.kind === pointing.what) {
        pointing.take({ what: "thing", number: first.number }, drawn);
      }
      return;
    }
    if (tools.group !== "place" && tools.group !== "select") this.use("select");
    this.clip.stop();
    chosen.area = null;
    const { kinds } = this.layers;
    if (things.some(({ kind }) => !kinds.has(kind))) {
      this.layers = {
        ...this.layers,
        kinds: new Set([...kinds, ...things.map(({ kind }) => kind)]),
      };
    }
    chosen.choose(numbers);
  }

  /** The same for regions. */
  pickRegions(numbers: readonly number[]): void {
    const [number] = numbers;
    if (number === undefined) this.chosen.mark = null;
    else this.pickMark({ kind: "region", number });
    if (numbers.length > 1 && !this.pointing.what) this.chosen.chooseRegions(numbers);
  }

  /** The same for a region or a camera. */
  pickMark(mark: Mark): void {
    const { drawn, layers, pointing, tools } = this;
    if (pointing.what) {
      if (mark.kind === pointing.what) pointing.take({ what: "mark", mark }, drawn);
      return;
    }
    const group = mark.kind === "region" ? "regions" : "cameras";
    if (tools.group !== group) this.use(group);
    if (!layers[group]) this.layers = { ...layers, [group]: true };
    this.chosen.mark = mark;
  }

  /** Goes to the values of what is chosen, to type others. */
  readonly editValues = (): void => {
    this.asksValues = true;
    this.#shell.unfold("inspector");
  };

  /** Chooses an item table or a random group, whose values show then. */
  pickTable(table: TableMark): void {
    this.use("select");
    this.chosen.choose([]);
    this.chosen.table = table;
  }

  /** Makes an item table or a random group, and goes to its name. */
  async addTable(kind: TableKind): Promise<void> {
    const number = await this.tables.add(kind);
    if (number === null) return;
    this.pickTable({ kind, number });
    this.editValues();
  }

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

  /** Makes the picture that the game shows as the map's minimap from how the map looks now. */
  readonly makeMinimap = async (): Promise<void> => {
    const pixels = await this.#minimapPixels();
    if (pixels !== null && (await this.edit(() => messages.setMinimap({ pixels })))) {
      this.#shell.say(t("terrain.minimapMade"));
    }
  };

  /**
   * Has the save that comes write such a picture, when the map is another one than it was saved as. A map that this page has
   * not drawn yet keeps its own, and a save goes on without one that cannot be made.
   */
  readonly freshenMinimap = async (): Promise<void> => {
    const { drawn } = this;
    if (drawn.scene === null) return;
    try {
      if (!(await messages.minimapIsOld())) return;
      // While another page shows, the map is drawn as it was when this one was left.
      drawn.show(this.#wanted);
      await drawn.caughtUp();
      const pixels = drawn.ready ? await this.#minimapPixels() : null;
      if (pixels !== null) await messages.keepMinimap({ pixels });
    } catch {
      // The save says what is wrong with the map, if anything is.
    }
  };

  async #minimapPixels(): Promise<string | null> {
    const { edges } = this.view;
    const picture = await this.view.picture(1024);
    if (!edges || !picture) return null;
    const playable = this.drawn.scene?.bounds?.playable ?? edges;
    return toText(gamePicture(picture, edges, playable));
  }

  /** The map to draw as it stands now, and how. */
  get #wanted() {
    const { map } = this.#shell;
    const pathing = this.layers.pathing !== "none";
    const { hour } = this.sight;
    const files = changedFiles();
    return map && { map, mode: settings.graphicsMode, hour, pathing, files };
  }

  /** Moves the view over what is chosen, else under the mouse. */
  readonly look = (): void => {
    const { regions, camera, things } = this.chosen;
    const { over } = this.mouse;
    const under = over && describe(over, this.drawn);
    if (regions.length > 0) {
      this.view.frame(
        around(
          regions.flatMap(({ left, bottom, right, top }) => [
            { x: left, y: bottom },
            { x: right, y: top },
          ]),
        ),
      );
    } else if (camera) this.view.frame(around([camera]));
    else if (things.length > 0) this.view.frame(around(things));
    else if (under) this.view.frame(around([under]));
  };

  /** Moves the view over the next of the things chosen, one after the other, or over the one before when `by` is -1. */
  readonly lookAlong = (by: 1 | -1): void => {
    const { things } = this.chosen;
    const last = things.findIndex(({ number }) => number === this.#lookedAt);
    const next = last < 0 ? (by > 0 ? 0 : things.length - 1) : last + by + things.length;
    const thing = things[next % things.length];
    if (!thing) return;
    this.#lookedAt = thing.number;
    this.view.frame(around([thing]));
  };

  /** Keeps the view in step with the map and with what the user does, while the page that calls it shows. */
  follow(): void {
    const { chosen, drawn, mouse, view } = this;
    $effect(() => {
      const wanted = this.#wanted;
      untrack(() => {
        const info = wanted?.map.info ?? null;
        if (info !== this.#map) this.#forget();
        this.#map = info;
        drawn.show(wanted);
      });
    });
    $effect(() => {
      view.layers = { ...this.layers, gridColor: this.sight.gridColor };
    });
    $effect(() => {
      view.ways = this.sight.ways;
    });
    $effect(() => view.choose(chosen.numbers, this.gizmo.isThere));
    $effect(() => view.mark(chosen.marks));
    $effect(() => view.showGhosts(mouse.shows?.ghosts ?? this.#hand.ghosts ?? none));
    $effect(() => view.draft(mouse.shows?.regions ?? none));
    $effect(() => view.outline(mouse.drag?.outlines ?? this.#hand.outlines ?? none));
    $effect(() => () => {
      mouse.drop();
      mouse.left();
      this.pointing.giveUp();
    });
  }

  /** Lets go of all that is of the map that was open. */
  #forget(): void {
    this.chosen.clear();
    this.clip.stop();
    this.tools.forgetMap();
    this.light.forget();
    this.mouse.forget();
    this.pointing.giveUp();
    this.dialog = null;
  }
}
