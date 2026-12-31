import {
  FromMap,
  type MapForceShare,
  type MapPlayer,
  type MapPriority,
  type PlayerChange,
  type PlayersView,
  part,
  type StartPriority,
} from "../bridge/index.ts";
import { type Shell, tried } from "../controls/index.ts";
import { settingParts } from "./parts.ts";

const messages = part("mapSettings");

/** The map's players, who is in which force, and near whom each is to start. */
export class MapPlayers {
  readonly #shell: Shell;
  readonly #view: FromMap<object, PlayersView>;

  /** All of it; null until it is there. */
  readonly view: PlayersView | null = $derived.by(() => this.#view.get({}));

  /** The players that the map has. */
  readonly there: MapPlayer[] = $derived.by(
    () => this.view?.players.filter(({ controller }) => controller !== "none") ?? [],
  );

  /** Those of them that somebody plays: the game goes by a priority of no other. */
  readonly users: MapPlayer[] = $derived.by(() =>
    this.there.filter(({ controller }) => controller === "user"),
  );

  constructor(shell: Shell) {
    this.#shell = shell;
    this.#view = new FromMap(shell, settingParts, () => messages.players());
  }

  get problem(): string {
    return this.#view.problem({}) || (this.view?.readOnly ?? "");
  }

  get editable(): boolean {
    return this.view?.readOnly === null;
  }

  /** The place of the force that a player is in; null for none. */
  forceOf(player: number): number | null {
    const at = this.view?.forces.findIndex(({ players }) => players.includes(player)) ?? -1;
    return at < 0 ? null : at;
  }

  /** How much a player is to start near another one, or far from it. */
  priorityOf(enemies: boolean, player: number, other: number): MapPriority {
    const all = enemies ? this.view?.enemyPriorities : this.view?.allyPriorities;
    return all?.find((each) => each.player === player && each.other === other)?.priority ?? "none";
  }

  /** Waits for an edit until the page shows it, and says why the core refused it. True when it worked. */
  #edit(edit: Promise<unknown>): Promise<boolean> {
    return tried(this.#shell, async () => {
      await edit;
      await this.#view.caughtUp({});
    });
  }

  readonly set = (number: number, values: Omit<PlayerChange, "number">): Promise<boolean> =>
    this.#edit(messages.setPlayers({ players: [{ number, ...values }] }));

  readonly useForces = (values: { custom?: boolean; fixed?: boolean }): Promise<boolean> =>
    this.#edit(messages.useForces(values));

  readonly addForce = (): Promise<boolean> => this.#edit(messages.addForce());

  readonly renameForce = (force: number, name: string): Promise<boolean> =>
    this.#edit(messages.setForce({ force, name }));

  /** Has a force's players share something, or no longer. What needs that goes with it, and what it needs comes. */
  readonly share = (force: number, what: MapForceShare, on: boolean): Promise<boolean> => {
    const had = this.view?.forces[force]?.shares ?? [];
    const shares = on
      ? [...had, what]
      : had.filter((each) => each !== what && !needs[each].includes(what));
    return this.#edit(messages.setForce({ force, shares }));
  };

  readonly removeForce = (force: number): Promise<boolean> =>
    this.#edit(messages.removeForce({ force }));

  readonly move = (players: number[], force: number): Promise<boolean> =>
    this.#edit(messages.movePlayers({ players, force }));

  readonly setPriorities = (enemies: boolean, priorities: StartPriority[]): Promise<boolean> =>
    this.#edit(messages.setPriorities({ enemies, priorities }));
}

/** What each thing shared cannot be without. */
const needs: Record<MapForceShare, readonly MapForceShare[]> = {
  allied: [],
  alliedVictory: [],
  vision: [],
  control: ["vision"],
  advancedControl: ["vision", "control"],
};
