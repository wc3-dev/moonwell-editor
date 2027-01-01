import {
  type CampaignView,
  FromMap,
  type NewValue,
  part,
  type SheetView,
} from "../bridge/index.ts";
import type { Shell } from "../controls/index.ts";
import type { CampaignSheet } from "../fields/index.ts";

const messages = part("campaign");

/** What the open campaign has in its own file: its settings, its buttons and its maps. Its page and the settings share it. */
export class CampaignData {
  readonly #view: FromMap<object, CampaignView>;

  /** All of it; null until it is there. */
  readonly view: CampaignView | null = $derived.by(() => this.#view.get({}));

  constructor(shell: Pick<Shell, "map">) {
    this.#view = new FromMap(shell, ["campaign", "strings", "imports"], () => messages.view());
  }

  /** Why it cannot be shown; "" when it can. */
  get problem(): string {
    return this.#view.problem({});
  }

  /** Whether it can be edited. */
  get editable(): boolean {
    return this.view?.readOnly === null;
  }

  /** A group of its settings, as those of a map are; null until it is there. */
  sheet(sheet: CampaignSheet): SheetView | null {
    const { view } = this;
    if (!view) return null;
    const { readOnly, choices, facts, general, screen } = view;
    return sheet === "campaignDescription"
      ? { readOnly, fields: general, choices, facts }
      : { readOnly, fields: screen, choices, facts: [] };
  }

  /** Sets settings as one edit, null for the standard one. It ends once the page has them. */
  async set(values: NewValue[]): Promise<void> {
    await messages.set({ values });
    await this.caughtUp();
  }

  /** Ends once `view` is that of the campaign as it is now. */
  caughtUp(): Promise<void> {
    return this.#view.caughtUp({});
  }
}
