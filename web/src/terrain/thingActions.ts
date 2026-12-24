import { type Arrangement, type PlacedThing, part, type ThingValues } from "../bridge/index.ts";
import { type Shell, t } from "../controls/index.ts";
import { settings } from "../settings/index.ts";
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
    const { group, selects } = this.#kit.tools;
    return group === "select" && selects === "ground";
  }

  /** Whether there is something chosen to copy. */
  get canCopy(): boolean {
    const { chosen } = this.#kit;
    return this.#choosesGround ? chosen.area !== null : chosen.numbers.length > 0;
  }

  // Choosing.

  /** Chooses all of the kinds that show; or the whole map's ground. */
  readonly chooseAll = (): void => {
    const { chosen, drawn, tools, view } = this.#kit;
    if (this.#choosesGround) {
      const { columns = 1, rows = 1 } = drawn.scene ?? {};
      chosen.area = { left: 0, bottom: 0, right: columns - 1, top: rows - 1 };
      return;
    }
    if (tools.group !== "place") tools.group = "select";
    const { kinds } = view.layers;
    this.#chooseWhere(({ kind }) => kinds.has(kind));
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
  placeMore({ kind, typeId, owner }: PlacedThing): void {
    const { tools } = this.#kit;
    tools.group = "place";
    tools.placing = { kind, typeId, owner: Math.max(owner, 0) };
  }

  // Changing those chosen.

  /** Sends an edit of the things chosen, or of the doodads and destructables among them; not when there are none. */
  #edit(numbers: number[], edit: (numbers: number[]) => Promise<unknown>): void {
    if (numbers.length > 0) void this.#kit.send(() => edit(numbers));
  }

  /** Turns each of them where it stands, by an eighth; or what is being pasted, by a quarter. */
  readonly turn = (): void => {
    const { chosen, clip } = this.#kit;
    if (clip.pasting) void this.arrange("left");
    else {
      this.#edit(chosen.numbers, (numbers) =>
        messages.turn({ numbers, degrees: 45, together: false }),
      );
    }
  };

  /** Turns or mirrors them about their middle; or what is being pasted. */
  async arrange(how: Arrangement): Promise<void> {
    const { chosen, clip, send } = this.#kit;
    if (!clip.pasting) {
      this.#edit(chosen.numbers, (numbers) => messages.arrange({ numbers, how }));
    } else if ((await send(() => messages.arrangeClip({ how }))) !== undefined) {
      await this.paste();
    }
  }

  /** Gives some of them other properties, as many as are given. Ends once they have them. */
  async set(numbers: number[], values: ThingValues): Promise<void> {
    await this.#kit.edit(() => messages.setProperties({ numbers, values }));
  }

  /** Gives the units and start locations among them to a player. */
  async own(owner: number): Promise<void> {
    const numbers = this.#kit.chosen.numbers;
    await this.#kit.edit(() => messages.own({ numbers, owner }));
  }

  /** Gives the doodads and destructables among them a size, the same each way. */
  async scale(scale: number): Promise<void> {
    await this.set(this.#kit.chosen.doodads, { scaleX: scale, scaleY: scale, scaleZ: scale });
  }

  readonly raise = (): void => this.#lift(16);
  readonly lower = (): void => this.#lift(-16);
  #lift(by: number): void {
    this.#edit(this.#kit.chosen.doodads, (numbers) => messages.lift({ numbers, by }));
  }

  readonly grow = (): void => this.#resize(1.1);
  readonly shrink = (): void => this.#resize(1 / 1.1);
  #resize(times: number): void {
    this.#edit(this.#kit.chosen.doodads, (numbers) => messages.resize({ numbers, times }));
  }

  /** Puts the doodads and destructables back on the ground. */
  readonly settle = (): void => {
    this.#edit(this.#kit.chosen.doodads, (numbers) => messages.settle({ numbers }));
  };

  /**
   * Moves them a step the way an arrow key points on the screen. One at a time: a key held down waits until the last step
   * is drawn.
   */
  async nudge(right: number, ahead: number): Promise<void> {
    const { chosen, edit, view } = this.#kit;
    if (this.#nudging || chosen.things.length === 0) return;
    this.#nudging = true;
    // The way the camera faces, to the nearest quarter.
    const turned = Math.round(view.camera.yaw / (Math.PI / 2)) * (Math.PI / 2);
    const [sin, cos] = [Math.round(Math.sin(turned)), Math.round(Math.cos(turned))];
    const [dx, dy] = [(right * cos + ahead * sin) * step, (ahead * cos - right * sin) * step];
    const things = chosen.things.map(({ number, x, y }) => ({ number, x: x + dx, y: y + dy }));
    await edit(() => messages.move({ things }));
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

  readonly cut = async (): Promise<void> => {
    if (await this.copy()) this.remove();
  };

  /** Has what was copied follow the mouse until a click puts it down. */
  readonly paste = async (): Promise<void> => {
    const { clip, send, tools } = this.#kit;
    const mode = settings.graphicsMode;
    const copied = await send(() => messages.clip({ mode }));
    if (copied === null) this.#say(t("terrain.nothingCopied"));
    if (!copied) return;
    if (tools.group !== "place") tools.group = "select";
    clip.pasted = copied;
  };
}
