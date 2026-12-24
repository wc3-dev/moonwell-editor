/**
 * What one kind of view, the camera's or the sun's, sees of the batches: which of each one's copies, in a list on the card
 * (copies.ts). A batch is looked through again only once the view has moved, so a view that keeps still costs nothing.
 */
import { mat4 } from "gl-matrix";
import type { Batch } from "./batches.ts";
import { CopyList, type Room } from "./copies.ts";
import { planesOf, seen } from "./culling.ts";

export class Sight {
  private readonly list: CopyList;
  private readonly rooms = new Map<Batch, { room: Room; seenAt: number }>();
  private readonly matrix = mat4.create();
  private sides = planesOf(this.matrix);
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

  /** Looks with this view-projection matrix from now on. */
  turn(viewProjection: mat4): void {
    if (this.view > 0 && mat4.exactEquals(this.matrix, viewProjection)) return;
    mat4.copy(this.matrix, viewProjection);
    this.sides = planesOf(viewProjection);
    this.view++;
  }

  /** The room of a batch with the copies seen, for `radii` how far each one reaches. `send` puts them on the card. */
  see(batch: Batch, radii: Float32Array): Room | null {
    const own = this.rooms.get(batch);
    if (!own) return null;
    if (own.seenAt === this.view) return own.room;
    own.seenAt = this.view;
    if (this.kept.length < batch.count) this.kept = new Uint32Array(batch.count);
    const count = seen(batch.instances, radii, this.sides, this.kept);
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
