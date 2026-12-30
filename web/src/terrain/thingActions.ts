import { type Arrangement, type CornerArea, type PlacedThing, part } from "../bridge/index.ts";
import { type Shell, t, tCount } from "../controls/index.ts";
import { settings } from "../settings/index.ts";
import { duplicate, isNoStart, make } from "./change.ts";
import { thingsOn } from "./choosing.ts";
import type { Held } from "./chosen.svelte.ts";
import { keptOn, roomFrom } from "./hands/edge.ts";
import type { Point } from "./hands/hand.ts";
import { middleOfMarks } from "./hands/marks.svelte.ts";
import type { Kit } from "./kit.ts";
import { same } from "./parts/chances.ts";

const messages = part("terrain");

/** How far the arrow keys move things, in the map's units. */
const step = 64;

/** What the user does with the things chosen, all of them as one edit, and with what was copied. */
export class ThingActions {
  readonly #kit: Kit;
  readonly #say: Shell["say"];
  #nudging = false;

  constructor(kit: Kit, say: Shell["say"]) {
    this.#kit = kit;
    this.#say = say;
  }

  /** Whether a piece of the ground is what the user chooses now. */
  get #choosesGround(): boolean {
    return this.#kit.tools.group === "selectArea";
  }

  /** The piece of the ground that the user has chosen; null for none. */
  get #area(): CornerArea | null {
    return this.#choosesGround ? this.#kit.chosen.area : null;
  }

  /** Whether there is something chosen to copy: a piece of the ground, or what can be there twice. */
  get canCopy(): boolean {
    return this.#area !== null || this.canDuplicate;
  }

  // Choosing.

  /** Has the user hold tools that choose what is on the map: the Select tool, unless it is one of the others already. */
  #takeSelect(): void {
    const { tools, use } = this.#kit;
    if (!tools.selects && !["selectArea", "place"].includes(tools.group)) use("select");
  }

  /** Chooses all things that show; or the whole map's ground. */
  readonly chooseAll = (): void => {
    const { chosen, drawn, shows } = this.#kit;
    if (this.#choosesGround) {
      const { columns = 1, rows = 1 } = drawn.scene ?? {};
      chosen.area = { left: 0, bottom: 0, right: columns - 1, top: rows - 1 };
      chosen.choose([]);
      return;
    }
    this.#takeSelect();
    this.#chooseWhere(shows);
  };

  /** Chooses all things of a type. */
  chooseLike({ kind, typeId }: PlacedThing): void {
    this.#chooseWhere((thing) => thing.kind === kind && thing.typeId === typeId);
  }

  #chooseWhere(is: (thing: PlacedThing) => boolean): void {
    const { chosen, drawn } = this.#kit;
    chosen.choose([...drawn.things.values()].filter(is).map(({ number }) => number));
  }

  /** Has the next click place more of what a thing is. */
  placeMore(thing: PlacedThing): void {
    const { tools, use } = this.#kit;
    use("place");
    tools.placeLike(thing);
  }

  // Hiding.

  /** Hides those chosen, until they are shown again. */
  readonly hide = (): void => this.#hide(this.#kit.chosen.numbers);

  /** Hides all but those chosen. */
  readonly hideOthers = (): void => {
    const { chosen, drawn } = this.#kit;
    const kept = new Set(chosen.numbers);
    this.#hide([...drawn.things.keys()].filter((number) => !kept.has(number)));
  };

  #hide(numbers: readonly number[]): void {
    this.#kit.hidden = new Set([...this.#kit.hidden, ...numbers]);
    this.#say(tCount("terrain.hidden", numbers.length));
  }

  /** Shows all that were hidden. Those that were chosen as they were are chosen again. */
  readonly showHidden = (): void => {
    this.#kit.hidden = new Set();
  };

  // Changing those chosen.

  /** Makes an edit of the things chosen, or of the doodads and destructables among them; not when there are none. */
  #edit(of: "numbers" | "doodads", edit: (numbers: number[]) => Promise<unknown>): void {
    const { inTurn, send } = this.#kit;
    void inTurn(async ({ now }) => {
      const numbers = now[of];
      if (numbers.length > 0) await send(() => edit(numbers));
    });
  }

  /** Whether what is moved may stand in others, from now on. */
  readonly switchOverlap = (): void => {
    const { tools } = this.#kit;
    tools.overlap = !tools.overlap;
    this.#say(tools.overlap ? t("terrain.overlap.on") : t("terrain.overlap.off"));
  };

  /** Puts the doodads and destructables on the ground, which they follow from then on. */
  readonly drop = (): void => {
    this.#edit("doodads", (numbers) => messages.settle({ numbers }));
  };

  /** Turns or mirrors them about their middle; or what is being pasted. */
  async arrange(how: Arrangement): Promise<void> {
    const { clip, inTurn, send, tools } = this.#kit;
    const { overlaps } = tools;
    if (!clip.pasting) {
      this.#edit("numbers", (numbers) => messages.arrange({ numbers, how, ...overlaps }));
      return;
    }
    const arranged = await clip.ask(() => inTurn(() => send(() => messages.arrangeClip({ how }))));
    if (arranged !== undefined) await this.paste();
  }

  /**
   * Moves them, or the regions or the camera chosen, a step the way an arrow key points on the screen, but not off the map. One at a
   * time: a key held down waits until the last step is drawn.
   */
  async nudge(right: number, ahead: number): Promise<void> {
    const { chosen, marks, view } = this.#kit;
    if (this.#nudging) return;
    this.#nudging = true;
    // The way the camera faces, to the nearest quarter.
    const turned = Math.round(view.camera.yaw / (Math.PI / 2)) * (Math.PI / 2);
    const [sin, cos] = [Math.round(Math.sin(turned)), Math.round(Math.cos(turned))];
    const [x, y] = [(right * cos + ahead * sin) * step, (ahead * cos - right * sin) * step];
    if (chosen.marks.length > 0) {
      if (this.#isOnMap([x, y])) await marks.move([x, y]);
    } else await make(this.#kit, { by: [x, y], turn: 0, step });
    this.#nudging = false;
  }

  /** Whether the regions or the camera chosen are on the map after a step, or no further off it than they are. */
  #isOnMap([x, y]: Point): boolean {
    const { chosen, view } = this.#kit;
    const { camera, regions } = chosen;
    const from: Point = camera ? [camera.x, camera.y] : middleOfMarks(regions);
    const to: Point = [from[0] + x, from[1] + y];
    return !view.edges || same(keptOn(roomFrom(view.edges, from), to), to);
  }

  readonly remove = (): void => {
    this.#edit("numbers", (numbers) => messages.remove({ numbers }));
  };

  // Copying.

  /** Copies the things chosen, or the piece of the ground with what stands on it. Gives whether it did. */
  readonly copy = async (): Promise<boolean> => {
    const { chosen, inTurn } = this.#kit;
    const area = this.#area;
    if (this.canCopy) return this.#anew(() => inTurn((held) => this.#copy(held, area)));
    // Nothing but start locations: what was copied before stays.
    if (chosen.numbers.length > 0) this.#say(t("terrain.startLocationOnce"));
    return false;
  };

  async #copy({ now }: Held, area: CornerArea | null): Promise<boolean> {
    const { drawn, send } = this.#kit;
    const { scene, things } = drawn;
    const numbers = area && scene ? thingsOn(things.values(), scene, area) : now.numbers;
    return (await send(() => messages.copy({ numbers, area }))) !== undefined;
  }

  /**
   * Copies something else, which then follows the mouse in the place of what did: a click puts down what was copied last. Gives
   * whether it was copied.
   */
  async #anew(copy: () => Promise<boolean | undefined>): Promise<boolean> {
    const { clip } = this.#kit;
    if (!clip.pasting) return (await copy()) === true;
    clip.stop();
    const copied = await clip.ask(async () => (await copy()) === true);
    if (copied !== undefined) await this.paste();
    return copied === true;
  }

  /** Whether there is something chosen to have twice: a player has one start location. */
  get canDuplicate(): boolean {
    return this.#kit.chosen.things.some(isNoStart);
  }

  /** Puts a copy of each right where it is, and chooses the copies. What was copied to be pasted stays. */
  readonly duplicate = async (): Promise<void> => {
    const { inTurn } = this.#kit;
    const count = await inTurn((held) => duplicate(this.#kit, held, [0, 0, 0]));
    // They look like one.
    if (count) this.#say(tCount("terrain.duplicated", count));
  };

  /** Copies them and takes them off the map, but for start locations: those are in no copy, so a paste could not bring them back. */
  readonly cut = async (): Promise<void> => {
    const { chosen, inTurn, send } = this.#kit;
    if (!chosen.things.every(isNoStart)) this.#say(t("terrain.startLocationStays"));
    if (!this.canCopy) return;
    const area = this.#area;
    // In one go: an undo that is asked for meanwhile takes back all of it.
    await this.#anew(() =>
      inTurn(async (held) => {
        const numbers = held.now.things.filter(isNoStart).map(({ number }) => number);
        const copied = await this.#copy(held, area);
        if (copied && numbers.length > 0) await send(() => messages.remove({ numbers }));
        return copied;
      }),
    );
  };

  /** Has what was copied follow the mouse until a click puts it down. */
  readonly paste = async (): Promise<void> => {
    const { clip, inTurn, send } = this.#kit;
    const mode = settings.graphicsMode;
    const copied = await clip.ask(() => inTurn(() => send(() => messages.clip({ mode }))));
    if (copied === undefined) return;
    if (!copied || (copied.columns === 0 && copied.things.length === 0)) {
      this.#say(t("terrain.nothingCopied"));
      return;
    }
    this.#takeSelect();
    this.#kit.chosen.mark = null;
    clip.pasted = copied;
  };
}
