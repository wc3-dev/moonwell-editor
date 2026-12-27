import { type Arrangement, type PlacedThing, part } from "../bridge/index.ts";
import { type Shell, t, tCount } from "../controls/index.ts";
import { settings } from "../settings/index.ts";
import { duplicate, make } from "./change.ts";
import { thingsOn } from "./choosing.ts";
import type { Kit } from "./kit.ts";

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

  /** Whether there is something chosen to copy. */
  get canCopy(): boolean {
    const { chosen } = this.#kit;
    return (this.#choosesGround && chosen.area !== null) || chosen.numbers.length > 0;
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

  /** Sends an edit of the things chosen, or of the doodads and destructables among them; not when there are none. */
  #edit(numbers: number[], edit: (numbers: number[]) => Promise<unknown>): void {
    if (numbers.length > 0) void this.#kit.send(() => edit(numbers));
  }

  /** Whether what is moved may stand in others, from now on. */
  readonly switchOverlap = (): void => {
    const { tools } = this.#kit;
    tools.overlap = !tools.overlap;
    this.#say(tools.overlap ? t("terrain.overlap.on") : t("terrain.overlap.off"));
  };

  /** Puts the doodads and destructables on the ground, which they follow from then on. */
  readonly drop = (): void => {
    this.#edit(this.#kit.chosen.doodads, (numbers) => messages.settle({ numbers }));
  };

  /** Turns or mirrors them about their middle; or what is being pasted. */
  async arrange(how: Arrangement): Promise<void> {
    const { chosen, clip, send, tools } = this.#kit;
    if (!clip.pasting) {
      this.#edit(chosen.numbers, (numbers) =>
        messages.arrange({ numbers, how, ...tools.overlaps }),
      );
    } else if ((await clip.ask(() => send(() => messages.arrangeClip({ how })))) !== undefined) {
      await this.paste();
    }
  }

  /**
   * Moves them, or the regions or the camera chosen, a step the way an arrow key points on the screen. One at a time: a key held down waits until the last step
   * is drawn.
   */
  async nudge(right: number, ahead: number): Promise<void> {
    const { chosen, marks, view } = this.#kit;
    if (this.#nudging) return;
    this.#nudging = true;
    // The way the camera faces, to the nearest quarter.
    const turned = Math.round(view.camera.yaw / (Math.PI / 2)) * (Math.PI / 2);
    const [sin, cos] = [Math.round(Math.sin(turned)), Math.round(Math.cos(turned))];
    const [x, y] = [(right * cos + ahead * sin) * step, (ahead * cos - right * sin) * step];
    if (chosen.marks.length > 0) await marks.move([x, y]);
    else await make(this.#kit, { by: [x, y], turn: 0, step });
    this.#nudging = false;
  }

  readonly remove = (): void => {
    this.#edit(this.#kit.chosen.numbers, (numbers) => messages.remove({ numbers }));
  };

  // Copying.

  /** Copies the things chosen, or the piece of the ground with what stands on it. Gives whether it did. */
  readonly copy = async (): Promise<boolean> => {
    const { chosen, drawn, send } = this.#kit;
    if (!this.canCopy) return false;
    const { scene, things } = drawn;
    const area = this.#choosesGround ? chosen.area : null;
    const numbers = area && scene ? thingsOn(things.values(), scene, area) : chosen.numbers;
    return (await send(() => messages.copy({ numbers, area }))) !== undefined;
  };

  /** Whether there is something chosen to have twice: a player has one start location. */
  get canDuplicate(): boolean {
    return this.#kit.chosen.things.some(({ kind }) => kind !== "startLocation");
  }

  /** Puts a copy of each right where it is, and chooses the copies. What was copied to be pasted stays. */
  readonly duplicate = async (): Promise<void> => {
    const count = await duplicate(this.#kit, [0, 0, 0]);
    // They look like one.
    if (count > 0) this.#say(tCount("terrain.duplicated", count));
  };

  /** Copies them and takes them off the map, but for start locations: those are in no copy, so a paste could not bring them back. */
  readonly cut = async (): Promise<void> => {
    const { things } = this.#kit.chosen;
    const numbers = things
      .filter(({ kind }) => kind !== "startLocation")
      .map(({ number }) => number);
    if (numbers.length < things.length) this.#say(t("terrain.startLocationStays"));
    // Nothing but start locations: what was copied before stays.
    if (things.length > 0 && numbers.length === 0) return;
    if (await this.copy()) this.#edit(numbers, (cut) => messages.remove({ numbers: cut }));
  };

  /** Has what was copied follow the mouse until a click puts it down. */
  readonly paste = async (): Promise<void> => {
    const { clip, send } = this.#kit;
    const mode = settings.graphicsMode;
    const copied = await clip.ask(() => send(() => messages.clip({ mode })));
    if (copied === null) this.#say(t("terrain.nothingCopied"));
    if (!copied) return;
    this.#takeSelect();
    this.#kit.chosen.mark = null;
    clip.pasted = copied;
  };
}
