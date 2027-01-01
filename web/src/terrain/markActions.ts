import {
  part,
  type SetCameraArgs,
  type SetRegionArgs,
  type SetRegionsArgs,
} from "../bridge/index.ts";
import { aimOf } from "./aim.ts";
import type { Point } from "./hands/hand.ts";
import type { Kit } from "./kit.ts";

const messages = part("terrain");

/** What the user does with the regions or the camera chosen. */
export class MarkActions {
  readonly #kit: Kit;

  constructor(kit: Kit) {
    this.#kit = kit;
  }

  /** Gives the region some values. Ends once it has them, and gives whether the core took them. */
  async setRegion(values: Omit<SetRegionArgs, "number">): Promise<boolean> {
    const { chosen, edit } = this.#kit;
    const number = chosen.region?.number;
    return number !== undefined && edit(() => messages.setRegion({ number, ...values }));
  }

  /** Gives all the regions chosen some values, as one undo. */
  async setRegions(values: Pick<SetRegionsArgs, "color" | "weather" | "sound">): Promise<boolean> {
    const { chosen, edit } = this.#kit;
    const numbers = chosen.regions.map(({ number }) => number);
    return numbers.length > 0 && edit(() => messages.setRegions({ numbers, ...values }));
  }

  /** The same for the camera. */
  async setCamera(values: Omit<SetCameraArgs, "number">): Promise<boolean> {
    const { chosen, edit } = this.#kit;
    const number = chosen.camera?.number;
    return number !== undefined && edit(() => messages.setCamera({ number, ...values }));
  }

  /** Makes a camera that sees what the view does. */
  readonly newCamera = async (): Promise<void> => {
    const { chosen, send, showMarks, view } = this.#kit;
    const choose = chosen.expect();
    const number = await send(() => messages.setCamera({ number: null, ...aimOf(view) }));
    if (number === undefined) return;
    showMarks("camera");
    choose({ kind: "camera", number });
  };

  /** Has the camera chosen see what the view does, which is never turned by angles of its own. */
  readonly aim = (): Promise<boolean> => {
    const { chosen, view } = this.#kit;
    const straight = { localPitch: 0, localYaw: 0, localRoll: 0 };
    return this.setCamera({ ...aimOf(view, chosen.camera?.farZ), ...straight });
  };

  /** Moves the regions or the camera so far, all as one edit. Ends once the view has it. */
  async move([x, y]: Point): Promise<void> {
    const { chosen, drawn, edit, inTurn } = this.#kit;
    if (x === 0 && y === 0) return;
    const number = chosen.camera?.number;
    const numbers = chosen.regions.map((region) => region.number);
    await inTurn(async () => {
      const camera = drawn.scene?.cameras.find((each) => each.number === number);
      if (camera) {
        const { number, x: left, y: bottom } = camera;
        await edit(() => messages.setCamera({ number, x: left + x, y: bottom + y }));
      } else if (numbers.length > 0) await edit(() => messages.setRegions({ numbers, x, y }));
    });
  }

  readonly remove = (): void => {
    const { chosen, inTurn, send } = this.#kit;
    const [regions, cameras] = (["region", "camera"] as const).map((of) =>
      chosen.marks.filter(({ kind }) => kind === of).map(({ number }) => number),
    ) as [number[], number[]];
    if (regions.length + cameras.length === 0) return;
    void inTurn(() => send(() => messages.removeMarks({ regions, cameras })));
  };
}
