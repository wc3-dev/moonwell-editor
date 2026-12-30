import { fitToScreen, watchSize } from "./canvasSize.ts";
import { singleBatch } from "./gl/batches.ts";
import { teamColor } from "./gl/color.ts";
import { GlHost } from "./gl/host.ts";
import { ModelDrawing } from "./gl/modelDrawing.ts";
import {
  filledIn,
  framingIn,
  front,
  lens,
  modelFrom,
  modelIn,
  poseOf,
  type ReadFile,
  type ShownModel,
  viewOf,
} from "./lone.ts";
import type { Framing } from "./model/bounds.ts";
import { type ParsedModel, sequenceFor } from "./model/mdx.ts";
import type { MapModel, Pose } from "./model/model.ts";
import { notchesOf } from "./wheel.ts";

/** How a model view stands. */
export type ModelState = {
  /** Whether its model shows: not yet, now, or why not. */
  status: "loading" | "shows" | "noWebGl" | "notFound" | "notLoaded" | "notRead" | "nothing";
  /** The names of the model's animations, in its order, and which of them plays; -1 for none. */
  animations: readonly string[];
  playing: number;
  /** The files of the model's textures that cannot be read. */
  missing: readonly string[];
  /** Whether it turns by itself, as it does until the user turns it. */
  turning: boolean;
  /** Whether the user has moved it up or down. */
  lifted: boolean;
};

/** What the view needs of the page it is in, and what it tells it. */
export type ModelHost = {
  /** Reads a file of the map or the game. */
  read: ReadFile;
  /** Whether the user has a touchpad: it tells two fingers that spread as Ctrl with the wheel. */
  touchpad?(): boolean;
  /** It stands another way. */
  changed(state: ModelState): void;
};

const start = { ...front, zoom: 1, lift: 0 };
/** How far the user may tilt, zoom and lift it. */
const tilts = { least: -1.2, most: 1.45 };
const zooms = { least: 0.25, most: 3.5, step: 1.12 };
const lifts = { most: 1.5, step: 0.1 };
/** Radians a second it turns by itself, and a pixel it turns with the mouse. */
const turning = 0.35;
const dragged = 0.01;

const between = (value: number, least: number, most: number) =>
  Math.min(Math.max(value, least), most);

const before: ModelState = {
  status: "loading",
  animations: [],
  playing: -1,
  missing: [],
  turning: true,
  lifted: false,
};

type Loaded = { shown: ShownModel; file: ParsedModel; framing: Framing };

/**
 * One model on a canvas of its own, drawn as the map view draws it. It plays the model's Stand and turns slowly, until the
 * user turns it with the mouse. The wheel zooms, and with Ctrl it lifts the model, or zooms too on a touchpad. Another size, animation or team colour does
 * not load the model anew.
 */
export class ModelView {
  readonly canvas: HTMLCanvasElement;
  readonly #host: ModelHost;
  readonly #gl: GlHost;
  #state = before;
  #loaded: Loaded | null = null;
  /** The model in the poses it has been asked for. */
  #posed = new Map<Pose, MapModel>();
  #drawing: ModelDrawing | null = null;
  #loading: AbortController | null = null;
  #camera = { ...start };
  #player = 0;
  #frame = 0;
  /** When the animation began, and the frame before was drawn, as performance.now gives them. */
  #began = 0;
  #last = 0;
  #closed = false;

  constructor(host: ModelHost) {
    this.#host = host;
    this.canvas = document.createElement("canvas");
    this.canvas.className = "block size-full touch-none cursor-grab active:cursor-grabbing";
    this.canvas.setAttribute("role", "img");
    this.#gl = new GlHost(this.canvas, this.#build);
    this.#follow();
  }

  /** Shows the view in an element of the page, which it fills, until the function it gives is called; then it is done for. */
  readonly attach = (holder: HTMLElement): (() => void) => {
    holder.prepend(this.canvas);
    const unwatch = watchSize(this.canvas, (size) => this.#fit(size));
    this.#fit();
    return () => {
      unwatch();
      this.#close();
    };
  };

  get state(): ModelState {
    return this.#state;
  }

  /** Loads a model and shows it in place of the one before. */
  async show(shown: ShownModel): Promise<void> {
    this.#gl.clear();
    this.#loading?.abort();
    this.#loaded = null;
    this.#posed.clear();
    this.#camera = { ...start };
    this.#state = before;
    this.#host.changed(before);
    this.#redraw();
    if (!this.#gl.gl) return this.#change({ status: "noWebGl" });

    const loading = new AbortController();
    this.#loading = loading;
    const read = await modelFrom(this.#host.read, shown, loading.signal);
    if (loading.signal.aborted) return;
    if (typeof read === "string") return this.#fail(read);

    const animations = read.Sequences.map(({ Name }) => Name);
    const playing = sequenceFor(animations, "stand");
    const pose = poseOf(playing);
    const model = modelIn(read, pose, shown.mode);
    if (!model) return this.#fail("notRead");
    this.#posed.set(pose, model);
    const framing = framingIn(read, model, playing);
    this.#loaded = { shown, file: read, framing };
    this.#change({ animations, playing });
    this.#gl.make();
  }

  /** Plays one of the model's animations, by its number, from its start. */
  play(animation: number): void {
    if (!this.#loaded || !(animation in this.#state.animations)) return;
    // One in which nothing shows may have been before.
    this.#change({ playing: animation, status: "shows" });
    this.#give();
  }

  /** Whose colour its team colour is, 0 for player 1. */
  set player(player: number) {
    if (player === this.#player) return;
    this.#player = player;
    this.#give();
  }

  /** Has it turn by itself again. */
  turn(): void {
    this.#change({ turning: true });
    this.#last = performance.now();
    this.#redraw();
  }

  /** Draws it on the colour that its place has now: another theme has another. */
  repaint(): void {
    this.#redraw();
  }

  /** Puts it back at the height it was at. */
  lower(): void {
    this.#camera.lift = 0;
    this.#change({ lifted: false });
    this.#redraw();
  }

  readonly #build = (gl: WebGL2RenderingContext): (() => void) => {
    if (!this.#loaded) return () => {};
    const { file, shown } = this.#loaded;
    const { path, mode } = shown;
    const gone = new AbortController();
    const drawing = new ModelDrawing(
      gl,
      mode,
      {
        read: (path, use, { classic, ...how } = {}) =>
          this.#host.read(path, classic ? "sd" : mode, use, { ...how, signal: gone.signal }),
        sharper: this.#redraw,
        model: (asked, pose, classic) => {
          if (asked !== path || classic) return undefined;
          const made = this.#posed.get(pose) ?? modelIn(file, pose, mode);
          if (made) this.#posed.set(pose, made);
          return made;
        },
        missing: (path) => {
          if (this.#state.missing.includes(path)) return;
          this.#change({ missing: [...this.#state.missing, path] });
        },
      },
      {
        arrived: () => {
          this.#change({ status: "shows" });
          this.#redraw();
        },
        nothing: () => this.#change({ status: "nothing" }),
      },
    );
    this.#drawing = drawing;
    this.#give();
    return () => {
      this.#drawing = null;
      gone.abort();
      drawing.dispose();
    };
  };

  // Gives what draws the model its pose and colour as they are now.
  #give(): void {
    if (!this.#loaded || !this.#drawing) return;
    const { shown, file } = this.#loaded;
    const texture = filledIn(file, shown.texture);
    const { playing, animations } = this.#state;
    this.#began = performance.now();
    const team = teamColor(this.#player);
    void this.#drawing.give(
      singleBatch(shown.path, texture, poseOf(playing), team, animations[playing]),
    );
    this.#redraw();
  }

  // Says why there is no model, on an empty canvas: the model before shows until then.
  #fail(status: ModelState["status"]): void {
    const { gl } = this.#gl;
    gl?.bindFramebuffer(gl.FRAMEBUFFER, null);
    gl?.clearColor(0, 0, 0, 0);
    gl?.clear(gl.COLOR_BUFFER_BIT);
    this.#change({ status });
  }

  #change(change: Partial<ModelState>): void {
    if (this.#closed) return;
    this.#state = { ...this.#state, ...change };
    this.#host.changed(this.#state);
  }

  // The mouse turns it, and the wheel zooms, or with Ctrl lifts it.
  #follow(): void {
    const { canvas } = this;
    let from: { x: number; y: number } | null = null;
    canvas.addEventListener("pointerdown", ({ clientX, clientY, pointerId }) => {
      from = { x: clientX, y: clientY };
      canvas.setPointerCapture(pointerId);
      if (this.#state.turning) this.#change({ turning: false });
    });
    canvas.addEventListener("pointermove", ({ clientX, clientY }) => {
      if (!from) return;
      const { yaw, pitch } = this.#camera;
      this.#camera.yaw = yaw + (clientX - from.x) * dragged;
      const tilted = pitch + (clientY - from.y) * dragged;
      this.#camera.pitch = between(tilted, tilts.least, tilts.most);
      from = { x: clientX, y: clientY };
      this.#redraw();
    });
    for (const end of ["pointerup", "pointercancel", "lostpointercapture"] as const) {
      canvas.addEventListener(end, () => {
        from = null;
      });
    }
    canvas.addEventListener(
      "wheel",
      (event) => {
        event.preventDefault();
        const way = -notchesOf(event);
        const { zoom, lift } = this.#camera;
        if (event.ctrlKey && this.#host.touchpad?.()) {
          // It grows as the fingers spread.
          this.#camera.zoom = between(zoom * Math.exp(event.deltaY / 100), zooms.least, zooms.most);
        } else if (event.ctrlKey) {
          this.#camera.lift = between(lift - way * lifts.step, -lifts.most, lifts.most);
        } else {
          this.#camera.zoom = between(zoom * zooms.step ** way, zooms.least, zooms.most);
        }
        this.#change({ turning: false, lifted: Math.abs(this.#camera.lift) > 1e-6 });
        this.#redraw();
      },
      { passive: false },
    );
  }

  #fit(size?: ResizeObserverSize): void {
    if (!fitToScreen(this.canvas, size)) return;
    // At once: another size has emptied the canvas.
    this.#draw(performance.now());
  }

  readonly #redraw = (): void => {
    if (this.#frame || this.#closed) return;
    this.#frame = requestAnimationFrame((now) => {
      this.#frame = 0;
      this.#draw(now);
      if (this.#drawing && (this.#state.turning || this.#drawing.moving)) this.#redraw();
    });
  };

  #draw(now: number): void {
    const { canvas } = this;
    // A window that was hidden drew no frames, and it is not to jump.
    const passed = between(now - this.#last, 0, 100) / 1000;
    this.#last = now;
    if (!this.#loaded || !this.#drawing) return;
    if (this.#state.turning) this.#camera.yaw -= turning * passed;
    const { framing } = this.#loaded;
    const { yaw, pitch, zoom, lift } = this.#camera;
    const view = viewOf(framing, yaw, pitch, zoom);
    view.z += lift * framing.radius;
    this.#drawing.draw({
      view,
      lens,
      width: canvas.width,
      height: canvas.height,
      time: Math.max(now - this.#began, 0) / 1000,
      background: colorBehind(canvas.parentElement),
    });
  }

  // Gives the graphics context back: a page may only have so many.
  #close(): void {
    this.#closed = true;
    this.#loading?.abort();
    cancelAnimationFrame(this.#frame);
    this.#gl.clear();
    this.#gl.gl?.getExtension("WEBGL_lose_context")?.loseContext();
    this.canvas.remove();
  }
}

/** The colour behind an element, so the model stands on the theme's; black where there is none. */
export function colorBehind(element: Element | null): [number, number, number] {
  const color = element ? getComputedStyle(element).backgroundColor : "";
  const [red = 0, green = 0, blue = 0] = color.match(/[\d.]+/g)?.map(Number) ?? [];
  // One that CSS has mixed is written `color(srgb 0.9 0.9 0.9)`, any other `rgb(230, 230, 230)`.
  const full = color.startsWith("color(") ? 1 : 255;
  return [red / full, green / full, blue / full];
}
