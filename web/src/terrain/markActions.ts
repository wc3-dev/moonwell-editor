import { part, type SetCameraArgs, type SetRegionArgs } from "../bridge/index.ts";
import { aimOf, viewThrough } from "./aim.ts";
import type { Kit } from "./kit.ts";

const messages = part("terrain");

/** What the user does with the region or camera chosen. */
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

  /** The same for the camera. */
  async setCamera(values: Omit<SetCameraArgs, "number">): Promise<boolean> {
    const { chosen, edit } = this.#kit;
    const number = chosen.camera?.number;
    return number !== undefined && edit(() => messages.setCamera({ number, ...values }));
  }

  /** Makes a camera that sees what the view does. */
  readonly newCamera = async (): Promise<void> => {
    const { chosen, send, view } = this.#kit;
    const number = await send(() => messages.setCamera({ number: null, ...aimOf(view.camera) }));
    if (number !== undefined) chosen.mark = { kind: "camera", number };
  };

  /** Has the camera chosen see what the view does. */
  readonly aim = (): Promise<boolean> => this.setCamera(aimOf(this.#kit.view.camera));

  /** Has the view show what the camera chosen sees. */
  readonly lookThrough = (): void => {
    const { chosen, view } = this.#kit;
    if (chosen.camera) view.move(viewThrough(chosen.camera));
  };

  readonly remove = (): void => {
    const { chosen, send } = this.#kit;
    const { region, camera } = chosen;
    if (!region && !camera) return;
    const [regions, cameras] = [region, camera].map((mark) => (mark ? [mark.number] : [])) as [
      number[],
      number[],
    ];
    void send(() => messages.removeMarks({ regions, cameras }));
  };
}
