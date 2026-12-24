import { untrack } from "svelte";
import {
  address,
  errorText,
  type GraphicsMode,
  type MapInfo,
  part,
  type ThingKind,
  toText,
} from "../bridge/index.ts";
import { type Shell, t } from "../controls/index.ts";
import { allLayers, type Layers, MapView, type Mark } from "../mapView/index.ts";
import { settings } from "../settings/index.ts";
import { around } from "./change.ts";
import { Chosen } from "./chosen.svelte.ts";
import { Clip } from "./clip.svelte.ts";
import { DrawnMap } from "./drawnMap.svelte.ts";
import { describe, describeThing, type Found } from "./found.ts";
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
import { MarkActions } from "./markActions.ts";
import { gamePicture } from "./minimap.ts";
import { Mouse } from "./mouse.svelte.ts";
import { Offers } from "./offers.svelte.ts";
import { Pointing } from "./pointing.svelte.ts";
import { ThingActions } from "./thingActions.ts";
import { type ToolGroup, Tools } from "./tools.svelte.ts";

const messages = part("terrain");

/** A short message over the map. */
export type Note = { text: string; warn: boolean };

/** The dialogs of the page. */
export type TerrainDialog =
  | "bounds"
  | "tileset"
  | "replaceTiles"
  | "replaceThings"
  | "heights"
  | "itemTables"
  | "randomGroups"
  | "properties";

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
  /** What the view shows, whatever map is open. */
  layers = $state.raw<Layers>(allLayers);
  /** Whether the minimap shows. */
  minimap = $state(true);
  /** What a click with no tool in hand picked. */
  picked = $state.raw<Found | null>(null);
  dialog = $state.raw<TerrainDialog | null>(null);
  /** The ground at the view's corners. */
  seen = $state.raw<[number, number][]>([]);
  /** Goes up when the map looks another way from above. */
  pictures = $state(0);

  readonly #shell: Shell;
  readonly #hands;
  /** The map that what is chosen is of. */
  #map: MapInfo | null = null;

  constructor(shell: Shell) {
    this.#shell = shell;
    this.view = new MapView({
      file: (path, { mode, tileset }) => address("assets", "file", { path, mode, tileset }),
      moved: () => {
        this.seen = this.view.seen;
      },
      changed: () => {
        this.pictures++;
      },
      touchpad: () => settings.cameraControls === "touchpad",
    });
    this.drawn = new DrawnMap(this.view);
    this.tools = new Tools(() => this.offers.palette);
    this.offers = new Offers(shell, this.drawn, () => this.tools);
    this.chosen = new Chosen(this.drawn);
    this.mouse = new Mouse(
      this.view,
      () => this.#hand,
      () => this.pointing.what,
    );
    // Not while a click places more, which the gizmo would take.
    const places = () => this.tools.group === "place" && this.offers.placeType !== null;
    this.gizmo = new Gizmo(this, () => this.choosesThings && !places());
    this.things = new ThingActions(this, shell.say);
    this.marks = new MarkActions(this);
    const things = new ThingsHand(this);
    const marks = new MarksHand(this);
    const brush = new BrushHand(this);
    this.#hands = {
      look: new LookHand(this, (found) => {
        this.picked = found;
      }),
      point: new LookHand(
        this,
        (found) => found && this.pointing.take(found, this.drawn),
        () => this.pointing.what,
      ),
      paste: new PasteHand(this),
      selectGround: new GroundHand(this),
      select: things,
      place: new PlaceHand(this, things, () => this.offers.placeType),
      regions: marks,
      cameras: marks,
      ground: brush,
      cliffs: brush,
      water: brush,
    } satisfies Record<string, Hand>;
  }

  /** What the left button does now. */
  readonly #hand: Hand = $derived.by(() => {
    const { group, selects } = this.tools;
    if (this.pointing.what) return this.#hands.point;
    if (this.clip.pasting) return this.#hands.paste;
    if (group === null) return this.#hands.look;
    return this.#hands[group === "select" && selects === "ground" ? "selectGround" : group];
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

  /** What the line at the foot of the map says: what is chosen, else picked, else under the mouse. */
  readonly named: { text: string; owner: string } | null = $derived.by(() => {
    const [thing, ...more] = this.chosen.things;
    if (more.length > 0) {
      return { text: t("terrain.chosenMany", { count: more.length + 1 }), owner: "" };
    }
    if (thing) return describeThing(thing);
    const { over } = this.mouse;
    return (
      (this.picked && describe(this.picked, this.drawn)) || (over && describe(over, this.drawn))
    );
  });

  /** Puts the tools of a group in the user's hand, or away when they have them already. */
  toggle(group: ToolGroup): void {
    this.use(this.tools.group === group ? null : group);
  }

  /** Puts the tools of a group in the user's hand; none for null. */
  use(group: ToolGroup | null): void {
    this.tools.group = group;
    this.clip.stop();
    this.chosen.mark = null;
    this.picked = null;
    if (group !== "select" && group !== "place") this.chosen.choose([]);
  }

  /** Has the next click place a thing of a kind. The type chosen stays when it is of that kind. */
  place(kind: ThingKind): void {
    this.use("place");
    if (this.tools.placing.kind !== kind) this.tools.placeKind(kind);
  }

  /** Has the Select tools choose things, or a piece of the ground. */
  choose(what: "things" | "ground"): void {
    this.tools.selects = what;
    this.chosen.area = null;
    if (what === "ground") this.chosen.choose([]);
  }

  /** Whether the tools in hand choose placed things, and nothing else has the mouse. */
  get choosesThings(): boolean {
    const { group, selects } = this.tools;
    const free = !this.clip.pasting && !this.pointing.what;
    return free && (group === "place" || (group === "select" && selects === "things"));
  }

  /** Lets go of one thing at a time: what is asked for, pasted, dragged or chosen, and then the type to place. */
  readonly letGo = (): void => {
    const { chosen, clip, mouse, pointing, tools } = this;
    if (pointing.what) pointing.giveUp();
    else if (clip.pasting) clip.stop();
    else if (mouse.drop()) return;
    else if (chosen.mark) chosen.mark = null;
    else if (chosen.area && tools.group === "select") chosen.area = null;
    else if (chosen.numbers.length > 0) chosen.choose([]);
    else if (tools.group === "place") tools.forgetMap();
    else this.picked = null;
  };

  /** Takes what is chosen off the map. */
  readonly remove = (): void => {
    if (this.chosen.mark) this.marks.remove();
    else this.things.remove();
  };

  /** Makes the picture that the game shows as the map's minimap from how the map looks now. */
  readonly makeMinimap = async (): Promise<void> => {
    const { edges } = this.view;
    const picture = this.view.picture(1024);
    if (!edges || !picture) return;
    const playable = this.drawn.scene?.bounds?.playable ?? edges;
    const pixels = toText(gamePicture(picture, edges, playable));
    if (await this.edit(() => messages.setMinimap({ pixels }))) {
      this.#shell.say(t("terrain.minimapMade"));
    }
  };

  /** Moves the view over what is chosen, else picked, else under the mouse. */
  readonly look = (): void => {
    const { region, camera, things } = this.chosen;
    const found = this.picked ?? this.mouse.over;
    const under = found && describe(found, this.drawn);
    if (region) this.view.frame(region);
    else if (camera) this.view.frame(around([camera]));
    else if (things.length > 0) this.view.frame(around(things));
    else if (under) this.view.frame(around([under]));
  };

  /** Keeps the view in step with the map and with what the user does, while the page that calls it shows. */
  follow(): void {
    const { chosen, drawn, mouse, view } = this;
    $effect(() => {
      const { map } = this.#shell;
      const pathing = this.layers.pathing !== "none";
      const wanted = map && { map, mode: settings.graphicsMode, pathing };
      untrack(() => {
        if (map?.info !== this.#map) this.#forget();
        this.#map = map?.info ?? null;
        drawn.show(wanted);
      });
    });
    $effect(() => {
      view.layers = this.layers;
    });
    $effect(() => {
      const { picked } = this;
      const alone = chosen.numbers.length === 0 && picked?.what === "thing";
      view.choose(alone ? [picked.number] : chosen.numbers);
    });
    $effect(() => view.mark(chosen.mark ?? markOf(this.picked)));
    $effect(() => view.showGhosts(mouse.shows?.ghosts ?? this.#hand.ghosts ?? none));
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
    this.mouse.forget();
    this.pointing.giveUp();
    this.picked = null;
    this.dialog = null;
  }
}

const markOf = (found: Found | null): Mark | null => (found?.what === "mark" ? found.mark : null);
