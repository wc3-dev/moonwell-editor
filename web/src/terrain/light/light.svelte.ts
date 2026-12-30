import { untrack } from "svelte";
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
import { againAt, hourBetween, isHour } from "./values.ts";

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

/** The core takes what comes with one number for one drag, a page's that was loaded again too, so they start at the time. */
let trails = Date.now();

/** What of the page the tool works with. */
type Editor = Pick<TerrainEditor, "drawn" | "edit" | "mode" | "send" | "showHour" | "sight">;

/**
 * The map's lights, as the Light tool shows and changes them: the one for the ground or the one for all that stands on it, each the map's
 * own or the tileset's, which can only be looked at. The map shows at the hour of what is worked on.
 */
export class LightTool {
  readonly #editor: Editor;
  readonly #shell: Pick<Shell, "say">;
  readonly #lights;
  readonly #stock;
  #kind = $state.raw<LightKind>("terrain");
  #lamp = $state(0);
  #mark = $state.raw<LightMark | null>(null);
  /** Another number each time the user chooses something else: what they did before that has no say any more. */
  #choice = 0;
  /** The lamps that the point chosen is one of, and the hours of all points of its value as the tool's own edits have them. */
  #known: readonly LampView[] = [];
  #hours: number[] = [];
  /** How many of the tool's own edits have yet to show. */
  #steps = 0;
  /** Goes up when something else than the drag of a point has changed the light. The drag is over then. */
  #others = $state(0);
  #drag = $state.raw<{ sent(): Promise<void> } | null>(null);
  /** Where a point is dragged to or was sent, until the core's answer has it there: the next change goes on from that. */
  #held = $state.raw<(LightMark & LightPoint & { kind: LightKind; lamp: number }) | null>(null);
  /** What the user is to say the path of a file for, as the core has no window to ask in; null for nothing. */
  asks = $state.raw<"import" | "export" | null>(null);

  constructor(editor: Editor, shell: Pick<Shell, "map" | "say">) {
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

  /** The lamp's values over the day, with what is dragged where the mouse has it, and what was sent there already. */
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
    return this.#drag !== null;
  }

  /** Another number once something else than a drag has changed the light: what is picked for a point starts anew. */
  get others(): number {
    return this.#others;
  }

  /** Chooses a point, and shows the map at its hour. */
  choose(mark: LightMark | null): void {
    this.#choose(mark);
    this.#showChosen();
  }

  /** Has the point chosen stay the same one whatever changes the light, such as an undo, while the component that calls it shows. */
  follow(): void {
    $effect(() => {
      // The lights are not asked for before the tool shows them.
      if (!this.#mark) return;
      void this.lamps;
      untrack(() => {
        if (this.#steps === 0) this.#keepUp(false);
      });
    });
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
    const [choice, shown] = [this.#choice, this.#editor.sight.hour];
    const place = this.#place(quality);
    const point = await this.#step(() =>
      this.#editor.send(() => messages.addPoint({ ...place, hour })),
    );
    if (point === undefined || this.#choice !== choice) return;
    this.#choose({ quality, point });
    this.#showChosen(shown);
  }

  /** Changes the point chosen. Gives whether the core took it. */
  readonly set = async (change: PointChange): Promise<boolean> => {
    const { chosen } = this;
    if (!chosen) return false;
    this.#dropDrag();
    const { quality, point } = chosen.mark;
    const fitted = this.#fitted(chosen, change);
    const [choice, place] = [this.#choice, this.#place(quality)];
    if (typeof fitted.hour === "number") this.#hours[point] = fitted.hour;
    const held = {
      ...place,
      point,
      hour: fitted.hour ?? chosen.hour,
      value: fitted.value ?? chosen.value,
    };
    this.#held = held;
    const taken = await this.#step(() =>
      this.#editor.edit(() => messages.setPoint({ ...place, point, ...fitted })),
    );
    // Another change or a drag can have taken its place.
    if (this.#held === held) this.#held = null;
    // What is typed is sent by a press elsewhere, which can be on another hour.
    if (taken && this.#choice === choice) this.#showChosen(chosen.hour);
    return taken;
  };

  /**
   * Has the point chosen follow the mouse; null when there is none. What comes faster than the core takes it goes together, and all of it
   * is one undo.
   */
  drag(): PointDrag | null {
    const { chosen } = this;
    if (!chosen) return null;
    this.#dropDrag();
    const { mark, hour, value } = chosen;
    const place = { ...this.#place(mark.quality), point: mark.point, trail: ++trails };
    const queue = new Queue<PointChange>((changes) => {
      const sent = this.#editor.send(() =>
        messages.setPoint(Object.assign({ ...place }, ...changes)),
      );
      void this.#step(() => sent);
      return sent;
    });
    let held = { ...mark, kind: this.kind, lamp: this.lamp, hour, value };
    this.#held = held;
    const drag = { sent: () => queue.done() };
    this.#drag = drag;
    return {
      move: (change) => {
        // The point can be another one by now, or gone.
        if (this.#drag !== drag) return;
        const fitted = this.#fitted(chosen, change);
        held = { ...held, hour: fitted.hour ?? held.hour, value: fitted.value ?? held.value };
        this.#held = held;
        this.#hours[mark.point] = held.hour;
        this.#showChosen();
        queue.add(fitted);
      },
      end: async () => {
        await queue.done();
        await this.#caughtUp();
        if (this.#drag !== drag) return;
        this.#drag = null;
        this.#held = null;
        this.#showChosen(held.hour);
      },
    };
  }

  /** Takes the point chosen away. The one at midnight stays. */
  readonly remove = async (): Promise<void> => {
    const { chosen } = this;
    if (!chosen) return;
    const { mark } = chosen;
    const place = this.#place(mark.quality);
    const drag = this.#drag;
    this.#dropDrag();
    // Nothing is chosen from now on: in its place is another point before the answer is there.
    this.#choose(null);
    const choice = this.#choice;
    // What was dragged has its place too.
    if (drag) await drag.sent();
    const taken = await this.#step(() =>
      this.#editor.edit(() => messages.removePoint({ ...place, point: mark.point })),
    );
    if (!taken && this.#choice === choice) this.#choose(mark);
  };

  /** Has the value be the same all day: that of the point chosen. */
  readonly hold = async (): Promise<void> => {
    const { chosen } = this;
    if (!chosen) return;
    const { quality } = chosen.mark;
    const { hour } = chosen;
    const [choice, place] = [this.#choice, this.#place(quality)];
    const taken = await this.#step(() =>
      this.#editor.edit(() => messages.holdValue({ ...place, hour })),
    );
    if (taken && this.#choice === choice) this.#choose({ quality, point: 0 });
  };

  /** Lets go of what is of the map that was open. */
  forget(): void {
    this.#choice++;
    this.#mark = null;
    this.#dropDrag();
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

  #choose(mark: LightMark | null): void {
    sendTyped();
    this.#choice++;
    this.#mark = mark;
    this.#known = this.lamps;
    this.#hours = this.#hoursNow();
  }

  /**
   * Shows the map at the hour of the point chosen. A value that is the same all day has none.
   * @param shown The hour that the map showed at before; when the user has it show at another since, that one stays.
   */
  #showChosen(shown?: number): void {
    const { chosen } = this;
    if (shown !== undefined && !isHour(this.#editor.sight.hour, shown)) return;
    if (chosen && chosen.timeline.points.length > 1) this.#editor.showHour(chosen.hour);
  }

  async #change(edit: () => Promise<unknown>): Promise<void> {
    // Another light has other points.
    if (await this.#step(() => this.#editor.edit(edit))) this.choose(null);
  }

  /** Makes an edit of the tool's own, and ends once it shows. */
  async #step<Answer>(edit: () => Promise<Answer>): Promise<Answer> {
    this.#steps++;
    try {
      const answer = await edit();
      await this.#caughtUp();
      return answer;
    } finally {
      this.#steps--;
      if (this.#steps === 0) this.#keepUp(true);
    }
  }

  /**
   * Has the point chosen be the same one in the light as it is now, or none when it is gone, and ends a drag of it. After edits of the
   * tool's own it is that already.
   */
  #keepUp(own: boolean): void {
    const { lamps } = this;
    const mark = this.#mark;
    const now = this.#hoursNow();
    const isOwn = own && mark !== null && isHour(now[mark.point], this.#hours[mark.point], 0.02);
    if (lamps === this.#known || isOwn) {
      this.#known = lamps;
      // While one is dragged the page can be ahead.
      if (!this.#drag || isOwn) this.#hours = now;
      return;
    }
    this.#known = lamps;
    this.#dropDrag();
    if (!mark) return;
    const was = this.#hours[mark.point];
    const point = againAt(this.#hours, mark.point, now);
    this.#hours = now;
    this.#mark = point === null ? null : { ...mark, point };
    this.#showChosen(was);
  }

  /** The hours of the points of the value that has the point chosen, as the core has them. */
  #hoursNow(): number[] {
    const quality = this.#mark?.quality;
    if (!this.view?.own) return [];
    const timeline = this.lamps[this.lamp]?.values.find((each) => each.quality === quality);
    return timeline?.points.map(({ hour }) => hour) ?? [];
  }

  #dropDrag(): void {
    if (this.#drag) this.#others++;
    this.#drag = null;
    this.#held = null;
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
