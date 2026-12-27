import {
  FromMap,
  inSystemDialog,
  isRefusal,
  type LampView,
  type LightKind,
  type LightPoint,
  type LightQuality,
  type LightTimeline,
  type LightView,
  part,
  type SetLightPointArgs,
  type StockLight,
} from "../../bridge/index.ts";
import { type Shell, sayWhy, sendTyped, t } from "../../controls/index.ts";
import { Queue } from "../hands/queue.ts";
import type { TerrainEditor } from "../terrain.svelte.ts";
import { hourBetween } from "./values.ts";

const messages = part("light");

/** A point of a value's line, by its place in it. */
export type LightMark = { quality: LightQuality; point: number };

/** What becomes of a point. */
export type PointChange = Pick<SetLightPointArgs, "hour" | "value">;

/** The point chosen, with the line it is on. */
export type ChosenPoint = LightPoint & { mark: LightMark; timeline: LightTimeline };

/** What a drag does to the point chosen. */
export type PointDrag = {
  move(change: PointChange): void;
  /** The button is let go. */
  end(): Promise<void>;
};

let trails = 0;

/**
 * The map's lights, as the Light tool shows and changes them: the one for the ground or the one for all that stands on it, each the map's
 * own or the tileset's, which can only be looked at. The map shows at the hour of what is worked on.
 */
export class LightTool {
  readonly #editor: Pick<TerrainEditor, "drawn" | "edit" | "mode" | "send" | "showHour">;
  readonly #shell: Pick<Shell, "say">;
  readonly #lights;
  readonly #stock;
  #kind = $state.raw<LightKind>("terrain");
  #lamp = $state(0);
  #mark = $state.raw<LightMark | null>(null);
  /** Where a point is dragged to, until the core's answer has it there. */
  #held = $state.raw<(LightMark & LightPoint & { kind: LightKind; lamp: number }) | null>(null);
  /** What the user is to say the path of a file for, as the core has no window to ask in; null for nothing. */
  asks = $state.raw<"import" | "export" | null>(null);

  constructor(
    editor: Pick<TerrainEditor, "drawn" | "edit" | "mode" | "send" | "showHour">,
    shell: Pick<Shell, "map" | "say">,
  ) {
    this.#editor = editor;
    this.#shell = shell;
    // A light that is not the map's own is its tileset's, which another comes with a whole new scene.
    const version = () => `${shell.map?.state.parts.light?.version} ${editor.drawn.scenes}`;
    this.#lights = new FromMap(shell, version, messages.lights);
    this.#stock = new FromMap(shell, [], messages.stock);
  }

  /** Which of the two lights is worked on. */
  get kind(): LightKind {
    return this.#kind;
  }

  set kind(kind: LightKind) {
    this.choose(null);
    this.#kind = kind;
    this.#lamp = 0;
  }

  /** The light; null until it is known. */
  readonly view: LightView | null = $derived.by(
    () => this.#lights.get({ mode: this.#editor.mode })?.[this.#kind] ?? null,
  );

  /** Why it cannot be shown or changed; "" when it can. */
  readonly problem: string = $derived.by(
    () => this.#lights.problem({ mode: this.#editor.mode }) || (this.view?.problem ?? ""),
  );

  /** The game's own lights, to start from. */
  readonly stock: StockLight[] = $derived.by(
    () => this.#stock.get({ mode: this.#editor.mode }) ?? [],
  );

  readonly lamps: readonly LampView[] = $derived.by(() => this.view?.lamps ?? []);

  /** Which of its lamps shows, by its place. */
  get lamp(): number {
    return this.#lamp < this.lamps.length ? this.#lamp : 0;
  }

  set lamp(lamp: number) {
    this.choose(null);
    this.#lamp = lamp;
  }

  /** The lamp's values over the day, with what is dragged where the mouse has it. */
  readonly values: readonly LightTimeline[] = $derived.by(() => {
    const values = this.lamps[this.lamp]?.values ?? [];
    const held = this.#held;
    if (!held || held.kind !== this.#kind || held.lamp !== this.lamp) return values;
    return values.map((each) =>
      each.quality === held.quality && held.point < each.points.length
        ? { ...each, points: each.points.with(held.point, held) }
        : each,
    );
  });

  /** The point chosen; null for none. */
  readonly chosen: ChosenPoint | null = $derived.by(() => {
    const mark = this.#mark;
    if (!mark || !this.view?.own) return null;
    const timeline = this.values.find(({ quality }) => quality === mark.quality);
    const point = timeline?.points[mark.point];
    return timeline && point ? { ...point, mark, timeline } : null;
  });

  /** Whether a drag has the point chosen. */
  get isHeld(): boolean {
    return this.#held !== null;
  }

  /** Chooses a point, and shows the map at its hour. */
  choose(mark: LightMark | null): void {
    sendTyped();
    this.#mark = mark;
    this.#showChosen();
  }

  /** Turns the map's own light on or off. */
  turn(on: boolean): Promise<void> {
    return this.#change(() => messages.turn({ kind: this.kind, on, mode: this.#editor.mode }));
  }

  /** Has the map's own light go on from one of the game's, by the letter of a tileset that has it. */
  start(tileset: string): Promise<void> {
    const { kind } = this;
    return this.#change(() => messages.start({ kind, tileset, mode: this.#editor.mode }));
  }

  /** Gives the other light what this one has. */
  readonly copy = (): Promise<void> => this.#change(() => messages.copy({ from: this.kind }));

  /** Has the map's own light be what a file has. Without a path the core asks the user for one. */
  readonly import = (path?: string): Promise<void> =>
    this.#withFile("import", path, async () => {
      const imports = () => messages.import({ kind: this.kind, path: path ?? null });
      await (path === undefined ? inSystemDialog(imports) : imports());
      this.choose(null);
    });

  /** Writes the light to a file. */
  readonly export = (path?: string): Promise<void> =>
    this.#withFile("export", path, async () => {
      const { mode } = this.#editor;
      const exports = () => messages.export({ kind: this.kind, mode, path: path ?? null });
      const to = await (path === undefined ? inSystemDialog(exports) : exports());
      if (to !== null) this.#shell.say(t("terrain.light.exported", { path: to }));
    });

  /** Makes a point at an hour, with the value the line has there. */
  async add(quality: LightQuality, hour: number): Promise<void> {
    const point = await this.#editor.send(() =>
      messages.addPoint({ ...this.#place(quality), hour }),
    );
    if (point === undefined) return;
    await this.#caughtUp();
    this.choose({ quality, point });
  }

  /** Changes the point chosen. Gives whether the core took it. */
  readonly set = async (change: PointChange): Promise<boolean> => {
    const { chosen } = this;
    if (!chosen) return false;
    const { quality, point } = chosen.mark;
    const fitted = this.#fitted(chosen, change);
    const taken = await this.#editor.edit(() =>
      messages.setPoint({ ...this.#place(quality), point, ...fitted }),
    );
    await this.#caughtUp();
    if (taken) this.#showChosen();
    return taken;
  };

  /**
   * Has the point chosen follow the mouse; null when there is none. What comes faster than the core takes it goes together, and all of it
   * is one undo.
   */
  drag(): PointDrag | null {
    const { chosen } = this;
    if (!chosen) return null;
    const { mark, hour, value } = chosen;
    const place = { ...this.#place(mark.quality), point: mark.point, trail: ++trails };
    const queue = new Queue<PointChange>((changes) =>
      this.#editor.send(() => messages.setPoint(Object.assign({ ...place }, ...changes))),
    );
    let held = { ...mark, kind: this.kind, lamp: this.lamp, hour, value };
    this.#held = held;
    return {
      move: (change) => {
        const fitted = this.#fitted(chosen, change);
        held = { ...held, hour: fitted.hour ?? held.hour, value: fitted.value ?? held.value };
        this.#held = held;
        this.#showChosen();
        queue.add(fitted);
      },
      end: async () => {
        await queue.done();
        await this.#caughtUp();
        // Another drag may have begun meanwhile.
        if (this.#held !== held) return;
        this.#held = null;
        this.#showChosen();
      },
    };
  }

  /** Takes the point chosen away. The first of the day stays. */
  readonly remove = async (): Promise<void> => {
    const { chosen } = this;
    if (!chosen) return;
    const { quality, point } = chosen.mark;
    const taken = await this.#editor.edit(() =>
      messages.removePoint({ ...this.#place(quality), point }),
    );
    if (taken) this.choose(null);
  };

  /** Has the value be the same all day: that of the point chosen. */
  readonly hold = async (): Promise<void> => {
    const { chosen } = this;
    if (!chosen) return;
    const { quality } = chosen.mark;
    const { hour } = chosen;
    if (!(await this.#editor.edit(() => messages.holdValue({ ...this.#place(quality), hour })))) {
      return;
    }
    await this.#caughtUp();
    this.choose({ quality, point: 0 });
  };

  /** Lets go of what is of the map that was open. */
  forget(): void {
    this.#mark = null;
    this.#held = null;
    this.asks = null;
  }

  #place(quality: LightQuality) {
    return { kind: this.kind, lamp: this.lamp, quality };
  }

  /** The change with its hour where the point can go. */
  #fitted({ mark, timeline }: ChosenPoint, change: PointChange): PointChange {
    const { hour } = change;
    if (hour === undefined || hour === null) return change;
    return { ...change, hour: hourBetween(timeline.points, mark.point, hour) };
  }

  /** Shows the map at the hour of the point chosen. A value that is the same all day has none. */
  #showChosen(): void {
    const { chosen } = this;
    if (chosen && chosen.timeline.points.length > 1) this.#editor.showHour(chosen.hour);
  }

  async #change(edit: () => Promise<unknown>): Promise<void> {
    // Another light has other points.
    if (await this.#editor.edit(edit)) this.choose(null);
  }

  async #withFile(
    what: "import" | "export",
    path: string | undefined,
    go: () => Promise<void>,
  ): Promise<void> {
    try {
      await go();
      this.asks = null;
    } catch (error) {
      if (path === undefined && isRefusal(error, "noDialogs")) this.asks = what;
      else sayWhy(this.#shell, error);
    }
  }

  async #caughtUp(): Promise<void> {
    await this.#editor.drawn.caughtUp();
    await this.#lights.caughtUp({ mode: this.#editor.mode });
  }
}
