import type { GraphicsMode } from "../bridge/index.ts";
import type { Lens, View } from "./camera.ts";
import { singleBatch } from "./gl/batches.ts";
import { teamColor } from "./gl/color.ts";
import { GlHost } from "./gl/host.ts";
import { ModelDrawing } from "./gl/modelDrawing.ts";
import { type Framing, framingOf } from "./model/bounds.ts";
import { type ParsedModel, readModel, sequenceFor } from "./model/mdx.ts";
import { type MapModel, mapModel, type Pose } from "./model/model.ts";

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
  /** The address of a file of the map or the game, by its path, as a graphics mode has it. */
  file(path: string, mode: GraphicsMode): string;
  /** It stands another way. */
  changed(state: ModelState): void;
};

/** Which model to show: its file's path, the mode it is drawn in, and what its replaceable texture takes, if anything says. */
export type ShownModel = { path: string; mode: GraphicsMode; texture: string | null };

/** The replaceable textures the game fills in by what a map has, a cliff's and trees', where nothing says: Lordaeron's first. */
const standIns: Record<number, string> = {
  11: "ReplaceableTextures\\Cliff\\Cliff0.blp",
  31: "ReplaceableTextures\\LordaeronTree\\LordaeronSummerTree.blp",
  32: "ReplaceableTextures\\AshenvaleTree\\AshenTree.blp",
  33: "ReplaceableTextures\\BarrensTree\\BarrensTree.blp",
  34: "ReplaceableTextures\\NorthrendTree\\NorthTree.blp",
  35: "ReplaceableTextures\\Mushroom\\MushroomTree.blp",
  36: "ReplaceableTextures\\RuinsTree\\RuinsTree.blp",
  37: "ReplaceableTextures\\OutlandMushroomTree\\MushroomTree.blp",
};

const lens: Lens = { fieldOfView: Math.PI / 4, near: (distance) => distance / 50 };
/** Where the camera starts: before the model, a little to its left and above. */
const start = { yaw: -0.7 * Math.PI, pitch: 0.3, zoom: 1, lift: 0 };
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
 * user turns it with the mouse. The wheel zooms, and with Ctrl it lifts the model. Another size, animation or team colour does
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
    const sized = new ResizeObserver(() => this.#fit());
    holder.prepend(this.canvas);
    // Its size in the screen's pixels: on a screen of another scale nothing else is another.
    sized.observe(this.canvas, { box: "device-pixel-content-box" });
    this.#fit();
    return () => {
      sized.disconnect();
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
    const read = await readFrom(this.#host.file(shown.path, shown.mode), loading.signal);
    if (loading.signal.aborted) return;
    if (typeof read === "string") return this.#change({ status: read });

    const animations = read.Sequences.map(({ Name }) => Name);
    const playing = sequenceFor(animations, "stand");
    const pose = poseOf(playing);
    const model = modelIn(read, pose, shown.mode);
    if (!model) return this.#change({ status: "notRead" });
    this.#posed.set(pose, model);
    const framing = framingOf(model, [read.Sequences[playing], read.Info]);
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
    const drawing = new ModelDrawing(
      gl,
      mode,
      {
        file: (path, classic) => this.#host.file(path, classic ? "sd" : mode),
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
      drawing.dispose();
    };
  };

  // Gives what draws the model its pose and colour as they are now.
  #give(): void {
    if (!this.#loaded || !this.#drawing) return;
    const { shown, file } = this.#loaded;
    const filled = file.Textures.map(({ ReplaceableId }) => standIns[ReplaceableId ?? 0]);
    const texture = shown.texture ?? filled.find((path) => path !== undefined) ?? null;
    const { playing } = this.#state;
    this.#began = performance.now();
    this.#drawing.give(singleBatch(shown.path, texture, poseOf(playing), teamColor(this.#player)));
    this.#redraw();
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
        const way = Math.sign(event.deltaY);
        const { zoom, lift } = this.#camera;
        if (event.ctrlKey) {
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

  #fit(): void {
    const { canvas } = this;
    const scale = window.devicePixelRatio || 1;
    const width = Math.max(1, Math.round(canvas.clientWidth * scale));
    const height = Math.max(1, Math.round(canvas.clientHeight * scale));
    if (canvas.width === width && canvas.height === height) return;
    canvas.width = width;
    canvas.height = height;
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
    const { middle, radius } = this.#loaded.framing;
    const { yaw, pitch, zoom, lift } = this.#camera;
    const [x, y, z] = middle;
    const distance = (radius / Math.sin(lens.fieldOfView / 2)) * 0.95 * zoom;
    const view: View = { x, y, z: z + lift * radius, distance, yaw, pitch };
    this.#drawing.draw({
      view,
      lens,
      width: canvas.width,
      height: canvas.height,
      time: Math.max(now - this.#began, 0) / 1000,
      background: backgroundOf(canvas.parentElement),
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

/** The pose for an animation's number; a model without any just stands. */
const standing: Pose = [];
const poseOf = (animation: number): Pose => (animation < 0 ? standing : animation);

/** What is drawn of a model in a pose; undefined when its file names what it does not have, such as a bone. */
function modelIn(file: ParsedModel, pose: Pose, mode: GraphicsMode): MapModel | undefined {
  try {
    return mapModel(file, pose, mode);
  } catch {
    return undefined;
  }
}

/** The model at an address, or why there is none. */
async function readFrom(
  url: string,
  signal: AbortSignal,
): Promise<ParsedModel | "notFound" | "notLoaded" | "notRead"> {
  let data: ArrayBuffer;
  try {
    const response = await fetch(url, { signal });
    if (!response.ok) return response.status === 404 ? "notFound" : "notLoaded";
    data = await response.arrayBuffer();
  } catch {
    return "notLoaded";
  }
  try {
    return readModel(data);
  } catch {
    return "notRead";
  }
}

/** The colour behind an element, so the model stands on the theme's; black where there is none. */
function backgroundOf(element: Element | null): [number, number, number] {
  const color = element ? getComputedStyle(element).backgroundColor : "";
  const [red = 0, green = 0, blue = 0] = color.match(/[\d.]+/g)?.map(Number) ?? [];
  // One that CSS has mixed is written `color(srgb 0.9 0.9 0.9)`, any other `rgb(230, 230, 230)`.
  const full = color.startsWith("color(") ? 1 : 255;
  return [red / full, green / full, blue / full];
}
