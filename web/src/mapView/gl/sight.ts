/**
 * What one kind of view, the camera's or the sun's, sees of the batches: which of each one's copies, in a list on the card
 * (copies.ts). A batch is looked through again only once the view has moved, so a view that keeps still costs nothing.
 */
import type { Batch } from "./batches.ts";
import { CopyList, type Room } from "./copies.ts";
import { seen } from "./culling.ts";

export class Sight {
  private readonly list: CopyList;
  private readonly rooms = new Map<Batch, { room: Room; seenAt: number }>();
  private sides: Float32Array = new Float32Array(0);
  private kept = new Uint32Array(0);
  /** The number of the view it has: another once it has moved. */
  view = 0;

  constructor(gl: WebGL2RenderingContext) {
    this.list = new CopyList(gl);
  }

  /** Takes a batch in. */
  give(batch: Batch): void {
    this.rooms.set(batch, { room: this.list.room(batch.count), seenAt: -1 });
  }

  /** Forgets a batch. */
  drop(batch: Batch): void {
    const own = this.rooms.get(batch);
    if (own) this.list.giveBack(own.room);
    this.rooms.delete(batch);
  }

  /** Looks through a batch again, though the view keeps still: its copies reach further than they did. */
  again(batch: Batch): void {
    const own = this.rooms.get(batch);
    if (own) own.seenAt = -1;
  }

  /** Sees what is between these planes from now on (culling.ts). */
  turn(sides: Float32Array): void {
    const before = this.sides;
    if (sides.length === before.length && sides.every((part, at) => part === before[at])) return;
    this.sides = sides;
    this.view++;
  }

  /** The room of a batch with the copies seen, by their balls (culling.ts). `send` puts them on the card. */
  see(batch: Batch, balls: Float32Array): Room | null {
    const own = this.rooms.get(batch);
    if (!own) return null;
    if (own.seenAt === this.view) return own.room;
    own.seenAt = this.view;
    if (this.kept.length < batch.count) this.kept = new Uint32Array(batch.count);
    const count = seen(balls, this.sides, this.kept);
    this.list.fill(own.room, this.kept, count);
    return own.room;
  }

  /** Puts on the card what `see` found that was not there. */
  send(): void {
    this.list.send();
  }

  /** Forgets all batches. */
  clear(): void {
    this.rooms.clear();
    this.list.clear();
  }
}
