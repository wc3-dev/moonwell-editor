import type { SceneLights } from "../../bridge/index.ts";
import { type Lighting, lighting, type Shadow } from "./lighting.ts";
import { dropSky, MixedSky, plainSky, type SkyMaps, skyTurn } from "./sky.ts";

/** What lights a map at some hour. */
export type LitBy = {
  /** For the ground and the cliffs. */
  terrain: Lighting;
  /** For all that stands on it. */
  units: Lighting;
  /** The water's: the units', with an environment map of its own in HD and Definitive Edition. */
  water: Lighting;
};

/**
 * The lights the renderer draws by: those of the hour that the view shows, and those at noon, as pictures of the map have it. In HD
 * and Definitive Edition each has an environment map: the day's, the night's, or for some hours one between them. Those of the
 * game stay once they have loaded, so going from day to night and back loads nothing again. While one loads, a plain sky stands in
 * for the first, and the one before for any other.
 */
export class Lights {
  /** At the hour the view shows. */
  now: LitBy;
  noon: LitBy;
  readonly #gl: WebGL2RenderingContext;
  readonly #load: (path: string) => Promise<SkyMaps | null>;
  readonly #shadow: () => Shadow;
  readonly #mirrored: WebGLTexture | null;
  /** Null in Classic, which lights by no sky. */
  readonly #plain: SkyMaps | null;
  /** The environment maps by their paths; null for one that is not there. */
  readonly #skies = new Map<string, Promise<SkyMaps | null>>();
  /** What the land and the water have between day and night, made when first needed. */
  readonly #mixed: { land?: MixedSky; water?: MixedSky } = {};
  /** Which lights are wanted last, as an environment map may come late. */
  #wanted = 0;

  /**
   * @param mirrored The table of what a surface mirrors; null in Classic.
   * @param load Loads an environment map; null when it is not there, or comes too late.
   * @param shadow The light's shadows until a frame has drawn some.
   */
  constructor(
    gl: WebGL2RenderingContext,
    mirrored: WebGLTexture | null,
    noon: SceneLights,
    load: (path: string) => Promise<SkyMaps | null>,
    shadow: () => Shadow,
  ) {
    this.#gl = gl;
    this.#mirrored = mirrored;
    this.#load = load;
    this.#shadow = shadow;
    this.#plain = mirrored ? plainSky(gl) : null;
    this.noon = this.#litBy(noon, this.#plain, this.#plain);
    this.now = this.noon;
  }

  /** Draws by other lights, once their environment maps are there; until then it draws by them with those it has. */
  async set(noon: SceneLights, now: SceneLights, redraw: () => void): Promise<void> {
    const wanted = ++this.#wanted;
    const { terrain, water } = this.now;
    this.now = this.#litBy(now, terrain.sky, water.sky);
    this.noon = this.#litBy(noon, this.noon.terrain.sky, this.noon.water.sky);
    redraw();
    if (!this.#plain) return;
    const [then, day] = await Promise.all([this.#skiesOf(now), this.#skiesOf(noon)]);
    if (wanted !== this.#wanted) return;
    // At noon it is all day, so nothing is mixed for it.
    this.noon = this.#litBy(noon, day.land.byDay, day.water.byDay);
    const between = (place: "land" | "water") => {
      const { byDay, byNight } = then[place];
      if (!byDay || !byNight || byDay === byNight) return byDay ?? byNight;
      this.#mixed[place] ??= new MixedSky(this.#gl);
      return this.#mixed[place].of(byDay, byNight, now.night);
    };
    this.now = this.#litBy(now, between("land"), between("water"));
    redraw();
  }

  /** Frees the environment maps. */
  dispose(): void {
    this.#wanted++;
    if (this.#plain) dropSky(this.#gl, this.#plain);
    for (const sky of this.#skies.values()) {
      void sky.then((maps) => maps && dropSky(this.#gl, maps));
    }
    this.#skies.clear();
    this.#mixed.land?.dispose();
    this.#mixed.water?.dispose();
  }

  // The day's and the night's for each place. Of one that has no share the other stands in for it, so it need not load.
  async #skiesOf({ night, ...paths }: SceneLights) {
    const of = async (day: string, dark: string) => {
      const pair = [night < 1 ? day : dark, night > 0 ? dark : day];
      const [one, other] = await Promise.all(pair.map((path) => this.#sky(path)));
      return { byDay: one ?? other ?? null, byNight: other ?? one ?? null };
    };
    const [land, water] = await Promise.all([
      of(paths.sky, paths.nightSky),
      of(paths.waterSky, paths.nightWaterSky),
    ]);
    // Without a file, the water has the land's, and the land the plain one.
    const instead = { byDay: land.byDay ?? this.#plain, byNight: land.byNight ?? this.#plain };
    return {
      land: instead,
      water: { byDay: water.byDay ?? instead.byDay, byNight: water.byNight ?? instead.byNight },
    };
  }

  #sky(path: string): Promise<SkyMaps | null> {
    const known = this.#skies.get(path);
    if (known) return known;
    const loading = path ? this.#load(path) : Promise.resolve(null);
    this.#skies.set(path, loading);
    return loading;
  }

  #litBy({ terrain, units }: SceneLights, sky: SkyMaps | null, waterSky: SkyMaps | null): LitBy {
    const pbr = this.#plain !== null;
    const given = { shadow: this.#shadow(), mirrored: this.#mirrored, sky };
    const unitLight = { ...lighting(units, pbr, "units"), ...given };
    return {
      terrain: { ...lighting(terrain, pbr, "terrain"), ...given },
      units: unitLight,
      water: pbr ? { ...unitLight, sky: waterSky, skyTurn: skyTurn(null) } : unitLight,
    };
  }
}
