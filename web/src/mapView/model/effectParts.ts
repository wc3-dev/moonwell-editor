/**
 * What the most used effects of Reforged and Definitive Edition give off (effects.ts), by the names of their files. They are
 * fitted to what the game shows of them in 3.0.1: in Definitive Edition, and those only Reforged has or has otherwise there.
 */
import type { GraphicsMode } from "../../bridge/index.ts";

/** Red, green and blue; a part over 1 is brighter than its picture. */
export type Color = readonly [number, number, number];
type Three = readonly [number, number, number];

/**
 * One kind of particle of an effect. It comes from nothing and goes to nothing, at its strongest half way. Lengths are in the
 * model's own units.
 */
export type Part = {
  /** Its picture, of Textures/FX, and how many that holds across and down: it goes through them once, or keeps the first. */
  picture: string;
  grid?: readonly [number, number];
  still?: boolean;
  /** Its colour, or those at its birth, half way and at its death, and how strong it is; over 1 it outshines its picture. */
  color: Color | readonly [Color, Color, Color];
  alpha: number;
  /** Whether it covers what is behind it, as smoke does; else it adds its light to that. */
  covers?: boolean;
  /** Half its width, or those at its birth, half way and at its death. */
  size: number | Three;
  /** How many seconds it lives, and how many there are at a time. */
  life: number;
  count: number;
  /** How high over the effect's place it starts, and how wide the square is it starts in, or how wide along x and y. */
  up?: number;
  around?: number | readonly [number, number];
  /** How fast it rises, and how many degrees from straight up it may go. */
  speed?: number;
  spread?: number;
  /** How tall it is, for a ray that stands over the effect's place. */
  tall?: number;
  /** Whether it goes where the effect goes, lies flat, and takes the team's colour. */
  follows?: boolean;
  flat?: boolean;
  team?: boolean;
  /** Whether it goes the way the effect's node points; else it rises, however that turns. */
  along?: boolean;
  /** How much nearer the camera it counts as being, for a light that shines over the thing it is part of. */
  over?: number;
  /** Whether all that stands over the ground hides it, for a light that shines from behind a thing. */
  beneath?: boolean;
};

const soft = "Flare/FlareSimple02_BW";
const bright = "Flare/FlareSimple_BW";
const star = "Flare/Flare_BW";
const ray = "Flare/FlareShot01_BW";
const embered = { picture: "Flare/FlareAmber_BW_4x2", grid: [4, 2] } as const;
const curling = { picture: "Swirl/T_FX_Whisps", grid: [2, 2] } as const;
const drifting = { picture: "Flipbooks/FB_Whisp_BW_8x8", grid: [8, 8] } as const;
const smoking = { picture: "Flipbooks/FB_SmokeBlur_BW_8x8", grid: [8, 8] } as const;
const clouding = { picture: "Flipbooks/T_FX_SmokeBlury_8x8", grid: [8, 8] } as const;

/** A light that stays: of its two particles one comes as the other goes. */
const glow = (color: Color, alpha: number, size: number, up = 0, more?: Partial<Part>): Part => ({
  picture: soft,
  color,
  alpha,
  size,
  up,
  life: 2,
  count: 2,
  follows: true,
  ...more,
});

/** Small lights that come and go about a place and drift upward. */
const sparks = (color: Color, count: number, around: number, more?: Partial<Part>): Part => ({
  picture: bright,
  color,
  alpha: 1.5,
  size: 5,
  life: 1.4,
  count,
  around,
  speed: 20,
  ...more,
});

/** Curls of flame that stand over a place, `size` wide. */
const flames = (color: Color, alpha: number, size: number, more?: Partial<Part>): Part => ({
  ...curling,
  color,
  alpha,
  size: [size * 0.6, size, size * 0.5],
  life: 0.8,
  count: 5,
  around: size * 0.8,
  speed: size * 2.2,
  ...more,
});

/** Smoke that rises `height` and thins, `size` wide half way. */
const smoke = (
  color: Color,
  alpha: number,
  size: number,
  height: number,
  more?: Partial<Part>,
): Part => ({
  ...smoking,
  covers: true,
  color,
  alpha,
  size: [size * 0.6, size, size * 1.4],
  life: 3,
  count: 4,
  around: size * 0.2,
  speed: height / 3,
  spread: 8,
  ...more,
});

/** The fire of a torch or a brazier: a wide dim light, a nearer one, and small flames with a spark now and then. */
const brazier = (far: Color, near: Color, flame: Color, strength = 1): readonly Part[] => [
  glow(far, 0.07 * strength, 150, 6),
  glow(near, 0.2 * strength, 72, 32),
  glow(flame, 0.8 * strength, 34, 12, { picture: bright }),
  flames(flame, 8, 13, { speed: 28 }),
  sparks(near, 1, 14, { size: [3, 4, 2], alpha: 2, life: 1, speed: 35, spread: 20 }),
];

/** How a fire differs from the largest a building burns with. */
type Fire = {
  /** How large it is and how bright its light, next to it. */
  size: number;
  strength: number;
  /** How much higher it burns, how many embers fly from it at a time, and how fast. */
  up?: number;
  embers?: number;
  flying?: number;
  /** Whether its clouds hide what is behind them. */
  covers?: boolean;
};

/** A fire that burns freely: a light over it, clouds of light that rise and redden, curls of flame and embers. */
const fire = (
  colors: readonly [Color, Color, Color],
  { size, strength, up = 0, embers = 8, flying = 80, covers = false }: Fire,
): readonly Part[] => {
  const [hot, warm] = colors;
  return [
    glow(hot, 0.3 * strength, 77 * size, 40 * size + up),
    {
      picture: soft,
      color: colors,
      alpha: 0.25 * strength,
      covers,
      size: [10 * size, 66 * size, 110 * size],
      up,
      life: 2,
      count: 7,
      around: 34 * size,
      speed: 78 * size,
    },
    {
      picture: "v/fadefire8x8",
      grid: [8, 8],
      color: colors,
      alpha: 5,
      size: [15 * size, 24 * size, 22 * size],
      up,
      life: 1.6,
      count: 5,
      around: 45 * size,
      speed: 80 * size,
      spread: 15,
    },
    {
      ...embered,
      color: [hot, hot, warm],
      alpha: 2.5,
      size: [5, 7, 4],
      up,
      life: 1.2,
      count: embers,
      around: 50 * size,
      speed: flying * size,
      spread: 25,
    },
  ];
};

/** A fire as Reforged has it: large curls of flame that stay low, a light round them and embers. */
const blaze = (
  colors: readonly [Color, Color, Color],
  { size, strength, up = 0, embers = 8, flying = 80 }: Fire,
): readonly Part[] => [
  glow(colors[1], 0.35 * strength, 110 * size, 24 * size + up, { over: 60 * size }),
  {
    picture: "v/fadefire8x8",
    grid: [8, 8],
    color: colors,
    alpha: 17 * strength,
    size: [34 * size, 52 * size, 50 * size],
    up: 10 * size + up,
    life: 1.4,
    count: 13,
    around: 50 * size,
    speed: 60 * size,
    spread: 20,
    over: 60 * size,
  },
  {
    ...embered,
    color: colors[0],
    alpha: 3,
    size: [4, 5, 3],
    up,
    life: 1.2,
    count: embers,
    around: 60 * size,
    speed: flying * size,
    spread: 25,
  },
];

/** A wall of rays that stands along the model's y axis, `wide` from end to end, with sparks at its foot. */
const wall = (wide: number, alpha: number): readonly Part[] => [
  {
    picture: ray,
    color: [1, 0.5, 0.98],
    alpha,
    size: [26, 38, 30],
    tall: 380,
    up: -40,
    life: 2.4,
    count: Math.round(wide / 28),
    around: [0, wide],
    along: true,
  },
  sparks([1, 0.85, 1], Math.round(wide / 18), wide, {
    around: [16, wide],
    size: 10,
    alpha: 3,
    speed: 25,
    along: true,
  }),
];

/** What shoots up from a trap: a beam that darkens as it rises, tongues of flame in it and embers. */
const column = (colors: readonly [Color, Color, Color], strength: number): readonly Part[] => [
  glow(colors[1], 0.5 * strength, 130, 130),
  {
    picture: soft,
    color: colors,
    alpha: 1.6 * strength,
    size: [12, 40, 60],
    life: 1,
    count: 10,
    around: 12,
    speed: 330,
    spread: 3,
  },
  {
    picture: "v/fadefire8x8",
    grid: [8, 8],
    color: colors,
    alpha: 10 * strength,
    size: [14, 30, 30],
    life: 0.9,
    count: 7,
    around: 24,
    speed: 310,
    spread: 4,
  },
  {
    ...embered,
    color: colors[0],
    alpha: 3,
    size: [8, 11, 6],
    life: 1,
    count: 9,
    around: 40,
    speed: 320,
    spread: 8,
  },
];

/** The cloud of flames, `size` wide, that Reforged's revenants stand in. */
const haunted = (color: Color, size: number, strength = 1): readonly Part[] => [
  glow(color, 0.4 * strength, size * 1.8, 0, { over: 40 }),
  {
    ...drifting,
    color,
    alpha: 9 * strength,
    size: [size * 0.6, size, size * 0.85],
    life: 2,
    count: 9,
    around: size * 2.6,
    speed: 20,
    over: 40,
  },
  sparks(color, 4, size * 2.2, { size: 7, speed: 30, over: 40 }),
];

/** Reforged's torch or brazier: its light is wider and paler than Definitive Edition's. */
const torch = (far: Color, near: Color, flame: Color, strength = 1): readonly Part[] => [
  glow(far, 0.25 * strength, 120, 10),
  glow(near, 0.7 * strength, 60, 14),
  flames(flame, 7 * strength, 18, { speed: 24 }),
  sparks(near, 1, 14, { size: [5, 6, 3], alpha: 2, life: 1, speed: 35, spread: 20 }),
];

/** The rays that stand over a rune, with sparks about it. */
const rays = (color: Color): readonly Part[] => [
  { picture: ray, color, alpha: 0.32, size: 36, tall: 122, life: 2, count: 2, follows: true },
  { picture: ray, color, alpha: 0.4, size: 7, tall: 140, life: 1.2, count: 5, around: 34 },
  sparks(color, 7, 54, { size: 6, speed: 24 }),
];

/** A light that shines from behind a thing that lies there to be taken, a star's rays, and a bow of rays over it. */
const shine = (
  color: Color,
  alpha: number,
  size: number,
  up: number,
  strength = 1,
): readonly Part[] => {
  const beneath = { beneath: true };
  return [
    glow(color, alpha * strength, size, up, beneath),
    glow([1, 0.9, 0.4], 2.5 * strength, 96, up, { ...beneath, picture: star, life: 3 }),
    glow([1, 0.9, 0.4], 0.5 * strength, 90, up, {
      ...beneath,
      picture: "v/RainbowLenseFlare_BW",
      life: 4,
    }),
    sparks([1, 0.8, 0.35], 3, 60, { size: 8, speed: 8 }),
  ];
};

/** The water of a fountain that shines, and the lights that wander about it. */
const fountain = (light: Color, middle: Color, ball: Color): readonly Part[] => [
  glow(light, 0.7, 130, 60, { over: 110 }),
  glow(middle, 0.7, 60, 60, { over: 110 }),
  sparks(ball, 5, 360, { size: 22, alpha: 2, up: 60, life: 5, speed: 8, over: 60 }),
];

const team = { team: true };
const white: Color = [1, 1, 1];
const orange: Color = [1, 0.55, 0.12];
const embers: readonly [Color, Color, Color] = [
  [1, 0.62, 0.2],
  [1, 0.4, 0.06],
  [1, 0.14, 0.02],
];

/** The colours of the nine runes that glow: of their rays, and of the light about them. */
const runes: readonly (readonly [Color, Color])[] = [
  [
    [1, 0.47, 0.38],
    [1, 0.38, 0.31],
  ],
  [
    [0.44, 1, 0.73],
    [0.35, 1, 0.7],
  ],
  [
    [1, 1, 0.96],
    [1, 0.97, 0.93],
  ],
  [
    [1, 0.85, 0.35],
    [1, 0.84, 0.38],
  ],
  [
    [0.44, 0.88, 1],
    [0.46, 0.9, 1],
  ],
  [
    [1, 0.42, 0.78],
    [1, 0.33, 0.71],
  ],
  [
    [0.56, 1, 0.36],
    [0.57, 1, 0.39],
  ],
  [
    [1, 0.6, 0.82],
    [1, 0.56, 0.8],
  ],
  [
    [1, 0.71, 0.37],
    [1, 0.6, 0.32],
  ],
];

const fires: Record<string, readonly Part[]> = {
  fire_brazier: brazier([1, 0.24, 0.2], [1, 0.46, 0], [1, 0.68, 0.2]),
  fire_brazier_green: brazier([0.37, 1, 0.28], [0.5, 1, 0.1], [0.85, 1, 0.25], 0.45),
  fire_brazier_purple: brazier([0.28, 0, 1], [0.6, 0.1, 1], [0.72, 0.3, 1], 1.35),
  fire_brazier_wide: brazier([1, 0.29, 0.21], [1, 0.46, 0], [1, 0.68, 0.2], 0.75),
  th_fire: [
    glow([1, 0.69, 0.4], 0.09, 104, 21),
    glow([1, 0.6, 0.36], 0.2, 42, 22),
    {
      picture: "Flipbooks/FB_Whisp_Fire_8x8",
      grid: [8, 8],
      color: [1, 0.85, 0.7],
      alpha: 9,
      size: [7, 13, 15],
      life: 0.9,
      count: 4,
      around: 8,
      speed: 28,
    },
    sparks([1, 0.8, 0.5], 2, 12, { size: 3, life: 0.8, speed: 35 }),
  ],
  tt_stand: [glow(orange, 0.32, 48, 24), flames([1, 0.68, 0.2], 12, 21, { up: 12 })],
  battrollweapon: [
    glow([1, 0.32, 0.1], 0.3, 34),
    flames([1, 0.6, 0.25], 9, 9),
    sparks(orange, 3, 20, { size: 3, spread: 60 }),
  ],

  building_fire_large: fire(embers, { size: 1, strength: 0.85 }),
  building_fire_medium: fire(embers, { size: 0.75, strength: 0.4, up: 14, embers: 4 }),
  building_fire_small: fire(embers, { size: 0.5, strength: 0.6, embers: 4 }),
  firepillarmedium: fire(embers, { size: 0.45, strength: 0.8, embers: 3 }),
  firerocksmall: fire(embers, { size: 0.6, strength: 1, up: 10, embers: 6 }),
  townburningfireemitter: fire(
    [
      [0.95, 0.46, 0.04],
      [0.85, 0.26, 0],
      [0.4, 0.04, 0],
    ],
    { size: 1.4, strength: 1.4, covers: true },
  ),
  townburningfireemitterblue: fire(
    [
      [0.12, 0.6, 0.95],
      [0, 0.34, 0.88],
      [0, 0.03, 0.4],
    ],
    { size: 1.4, strength: 1.3, covers: true },
  ),
  townburningfireemittergreen: fire(
    [
      [0.85, 1, 0.1],
      [0.5, 0.85, 0],
      [0.3, 0.6, 0],
    ],
    { size: 0.8, strength: 0.7, embers: 14, flying: 170, covers: true },
  ),
};

const smokes: Record<string, readonly Part[]> = {
  bubblegeyser: [
    sparks([0.9, 0.97, 1], 8, 46, { size: 8, alpha: 2, life: 0.8, speed: 12 }),
    smoke([0.5, 0.5, 0.5], 0.15, 34, 50, { count: 2 }),
  ],
  bubblegeysersteam: [
    sparks([0.9, 0.97, 1], 8, 46, { size: 8, alpha: 2, life: 0.8, speed: 12 }),
    smoke([0.8, 0.77, 0.73], 0.5, 34, 60, { count: 2, up: 10 }),
  ],
  building_smoke_small: [smoke([0.05, 0.05, 0.05], 0.5, 42, 110)],
  building_smoke_large: [smoke([0.05, 0.05, 0.05], 0.5, 66, 170)],
  bs_smoke: [smoke([0.6, 0.55, 0.55], 0.7, 32, 60, { count: 2 })],
  warwagon_idle: [smoke([1.25, 1.25, 1.2], 0.8, 40, 120)],
  warwagonsteam: [smoke([0.55, 0.45, 0.35], 0.3, 14, 70, { count: 6 })],
  demolishersmoke: [smoke([1, 0.62, 0.34], 0.7, 26, 45, { up: 10 })],
  shade: [
    smoke([0.95, 1, 0.85], 0.55, 44, 40, { count: 7, around: 50, over: 50 }),
    smoke([0.1, 0.12, 0.08], 0.5, 56, 20, { count: 3, around: 40 }),
  ],
  weapon_glow_darksmokerangerbow: [
    smoke([0.1, 0, 0], 0.5, 24, 10, { count: 3, over: 15 }),
    glow(white, 1.5, 20, 0, { ...team, picture: bright, over: 20 }),
  ],
  weapon_glow_darkranger: [glow(white, 0.15, 34, 0, team)],
  weapon_glow_darksmokeranger: [smoke([0.1, 0.02, 0.02], 0.25, 36, 20)],
  plaguecloud: [
    {
      ...clouding,
      covers: true,
      color: [0.2, 0.55, 0.2],
      alpha: 0.6,
      size: [50, 90, 100],
      up: 30,
      life: 4,
      count: 14,
      around: 200,
      speed: 6,
      spread: 90,
    },
    {
      ...clouding,
      covers: true,
      color: [0.55, 0.74, 0.02],
      alpha: 0.85,
      size: [55, 100, 110],
      up: 40,
      life: 4,
      count: 16,
      around: 110,
      speed: 6,
      spread: 90,
      over: 60,
    },
  ],
};

const fountains: Record<string, readonly Part[]> = {
  fountainoflife: fountain([0.1, 0.72, 1], [0.35, 1, 0.85], [0.15, 0.45, 1]),
  fountainofmana: fountain([0.62, 0.35, 1], [1, 0.6, 0.75], [0.45, 0.25, 1]),
  fountainofpower: fountain([0.42, 0.4, 1], [1, 0.5, 0.9], [0.6, 0.5, 1]),
  fountainoflifeblood: fountain([1, 0.1, 0.1], [1, 0.35, 0.3], [1, 0.15, 0.1]),
  fountainoflifedefiled: fountain([0.35, 1, 0.2], [0.8, 1, 0.4], [0.4, 1, 0.2]),
};

/** The flames along a doomguard's blade. */
const blade = (color: Color, strength: number): readonly Part[] => {
  const more = { around: 28, along: true, over: 40 };
  return [
    glow(color, 0.6 * strength, 66, 20, { over: 40 }),
    glow(color, 0.6 * strength, 66, 90, { over: 40 }),
    flames(color, 10 * strength, 32, { life: 1.1, count: 7, speed: 130, ...more }),
    { ...embered, color, alpha: 3, size: 8, life: 1, count: 5, speed: 90, ...more },
  ];
};

const units: Record<string, readonly Part[]> = {
  hero_glow: [
    glow(white, 0.46, 214, 6, { ...team, flat: true }),
    glow(white, 0.17, 132, 6, { ...team, flat: true }),
  ],
  waterelemental: [glow([0.55, 0.9, 1], 4, 46, 24, { over: 30 })],
  waterelementalbase: [glow([0.3, 0.7, 1], 1.6, 50, 12, { over: 30 })],
  banshee: [
    {
      ...drifting,
      color: [0.62, 0.5, 1],
      alpha: 14,
      size: [36, 64, 54],
      up: -20,
      life: 2.5,
      count: 5,
      around: 60,
      speed: 14,
      over: 30,
    },
  ],
  netherdragonglow: [glow([0.3, 0.3, 1], 0.9, 130, 0, { over: 30 })],
  netherdragonwings: [glow([0.45, 0.4, 1], 0.25, 44, 0, { over: 30 })],
  netherdragonsparks: [sparks([0.4, 0.3, 1], 5, 140)],
  tornadoelemental: [
    glow([0.5, 0.74, 1], 0.45, 170, 20),
    glow([0.5, 0.74, 1], 0.45, 250, 240),
    ...[
      [5, 80],
      [120, 110],
      [240, 160],
    ].map(
      ([up = 0, size = 0]): Part => ({
        picture: "Swirl/Tornado2b",
        color: [0.55, 0.82, 1],
        alpha: 4,
        size,
        up,
        life: 1.2,
        count: 3,
        flat: true,
      }),
    ),
  ],
  weapon_glow_circle: [glow(white, 0.5, 73, 4, team)],
  weapon_glow_bow: [glow(white, 0.25, 50, 8, team)],
  weapon_glow_shaft: [glow(white, 0.12, 44, 0, team)],
  weapon_glow_samurai: [glow(white, 0.12, 44, 0, team)],
  weapon_glow_lichgem: [
    glow(white, 0.12, 40, 0, team),
    glow(white, 1, 9, 0, { ...team, picture: bright }),
  ],
  frostwyrm: [glow(white, 1.2, 80, 0, team)],
  heroarchmageweapon: [glow([0.35, 0.55, 1], 0.35, 20)],
  glow: [glow([0.5, 0.75, 1], 0.25, 14)],
  frost: [smoke([1.4, 1.6, 1.9], 0.12, 40, 20)],
  frostmourn_stand: [
    glow([0.1, 0.7, 0.9], 0.6, 150, 40, { over: 60 }),
    {
      ...drifting,
      color: [0.35, 0.95, 1],
      alpha: 0.7,
      size: [60, 100, 80],
      up: 40,
      life: 3,
      count: 4,
      around: 110,
      speed: 12,
    },
  ],
  skeletonmage: [glow([0.7, 1, 0.3], 0.3, 14)],
  gryphonriderspark: [glow([0.4, 0.6, 1], 0.3, 24)],
  gnollwarden_flail: [
    glow([0.2, 0.25, 1], 0.6, 46, 0, { over: 30 }),
    glow([0.45, 0.6, 1], 1, 22, 0, { picture: bright, over: 30 }),
    glow([0.45, 0.55, 1], 3, 56, 0, {
      picture: "Flare/FlareLine_BW",
      life: 1.4,
      count: 1,
      over: 30,
    }),
    {
      picture: "v/Zap4x2Blue",
      grid: [4, 2],
      color: white,
      alpha: 1.5,
      size: 24,
      life: 0.5,
      count: 2,
      follows: true,
      over: 30,
    },
  ],
  doomguardweapon: blade([0.88, 1, 0.15], 1.6),
  burningarcher: [
    glow([1, 0.5, 0.08], 0.3, 50, 0, { over: 40 }),
    flames([1, 0.65, 0.2], 5, 16, { around: 46, over: 40 }),
    sparks([1, 0.7, 0.25], 5, 60, { size: 3, over: 40 }),
  ],
  weapon_glow_burningbow: [
    glow([1, 0.4, 0.08], 0.16, 44, 0, { over: 20 }),
    sparks([1, 0.7, 0.25], 3, 50, { size: 3, over: 20 }),
  ],
  infernal: [
    glow([0.78, 1, 0], 0.42, 62),
    flames([0.8, 1, 0.1], 4, 20, { count: 2, around: 40 }),
    {
      ...embered,
      color: [0.85, 1, 0.2],
      alpha: 2,
      size: 4,
      life: 1,
      count: 1,
      around: 40,
      speed: 40,
    },
  ],
  voidwalkerglow: [glow([0.88, 0.2, 1], 0.24, 38)],
  voidwalkereyeglow: [glow([1, 0.5, 1], 0.4, 8)],
  voidwalkersmoke: [
    glow([0.7, 0.15, 0.85], 0.14, 62),
    {
      ...clouding,
      covers: true,
      color: [0.6, 0.28, 0.68],
      alpha: 0.35,
      size: [22, 42, 50],
      life: 3,
      count: 6,
      around: 50,
      speed: 14,
    },
  ],
  wisp: [
    glow(white, 0.25, 84, 0, team),
    glow(white, 0.5, 20, 0, { ...team, picture: bright }),
    glow(white, 1.1, 100, 0, { ...team, picture: star, life: 1.2, count: 3 }),
    sparks(white, 4, 70, { ...team, size: 7, speed: 4 }),
  ],
  phoenix: [
    glow([1, 0.2, 0.1], 0.13, 150),
    {
      ...embered,
      color: [1, 0.5, 0.15],
      alpha: 2.5,
      size: 7,
      life: 1.4,
      count: 8,
      around: 170,
      speed: 30,
      spread: 60,
    },
  ],
  phoenixglow: [glow([1, 0.12, 0.2], 0.09, 110)],
  heroflamelord: [
    glow([1, 0.4, 0.1], 0.4, 60, 0, { over: 40 }),
    flames([1, 0.55, 0.15], 6, 26, { over: 40 }),
  ],
  heroflamelordbase: [glow([1, 0.2, 0.08], 0.25, 130)],
  firelordhands: [glow([1, 0.45, 0.1], 0.3, 40), flames([1, 0.6, 0.2], 5, 16)],
  revenantwaves: [
    glow([0.42, 0.9, 0.06], 0.42, 80),
    {
      ...clouding,
      color: [0.3, 0.8, 0.12],
      alpha: 0.26,
      size: [30, 50, 60],
      life: 3,
      count: 4,
      around: 90,
    },
  ],
  revenantwaveshands2: [glow([0.5, 1, 0.2], 0.2, 24)],
  revenant: [glow([0.22, 0.25, 1], 0.8, 76), sparks([0.35, 0.4, 1], 3, 80, { size: 14, alpha: 1 })],
  revenanthands: [glow([0.35, 0.45, 1], 0.2, 24)],
  revenanthands2: [glow([0.35, 0.45, 1], 0.2, 24)],
  healingward: [
    glow([1, 0.5, 0.15], 0.15, 90, 20),
    glow([1, 0.75, 0.35], 1.2, 16, 34, { picture: bright }),
    {
      picture: "Rune/Rune_OrcWard_BW_2x2",
      grid: [2, 1],
      still: true,
      color: [1, 0.68, 0.3],
      alpha: 3,
      size: 11,
      up: 14,
      life: 2.5,
      count: 3,
      around: 110,
      speed: 6,
    },
  ],
  sentryward: [
    glow([0.15, 1, 0.45], 0.08, 64, 12),
    sparks([0.3, 1, 0.6], 6, 80, { size: 4, up: 12, speed: 8 }),
  ],
};

/** The star over an arcane tower: a blue light with a level streak through it. */
const beacon: readonly Part[] = [
  glow([0.35, 0.4, 1], 0.4, 88, 0, { over: 40 }),
  glow([0.48, 0.79, 1], 2.6, 30, 0, { picture: bright, over: 40 }),
  glow([0.48, 0.78, 1], 3.5, 74, 0, { picture: "Flare/FlareLine_BW", over: 40 }),
];

const buildings: Record<string, readonly Part[]> = {
  egt_stand: beacon,
  wm_stand: [glow([1, 0.35, 0.1], 0.2, 40, 0, { over: 30 })],
  necropolis_tower: [
    glow([1, 0.38, 0.28], 0.42, 110, 0, { over: 60 }),
    glow([1, 0.6, 0.45], 1.5, 22, 0, { picture: bright, over: 60 }),
  ],
  hauntedmine_eyeglow: [
    glow([1, 0.4, 0.15], 1.8, 60, 0, { over: 60 }),
    glow([1, 0.65, 0.4], 3, 24, 0, { picture: bright, over: 60 }),
  ],
  aow_glow: [glow([0.42, 0.82, 1], 1.6, 50, 0, { over: 30 })],
  ancienteyeglowwonders: [glow([0.3, 0.8, 1], 1, 10)],
  aok_glow: [glow([1, 0.72, 0.35], 0.07, 80)],
  arcanevaultjewel: [glow([0.12, 0.3, 1], 0.35, 95), glow([0.35, 0.65, 1], 0.3, 44)],
  av_stand: [
    glow([0.12, 0.25, 1], 0.06, 190),
    {
      picture: "Rune/Rune_Teleport_Arcane_2x2",
      grid: [2, 2],
      still: true,
      color: [0.35, 0.65, 1],
      alpha: 1.5,
      size: 24,
      life: 3,
      count: 3,
      around: 330,
    },
  ],
  bos_stand: [
    glow([0.12, 0.65, 0.75], 0.2, 120, 90),
    {
      ...drifting,
      color: [0.3, 0.9, 1],
      alpha: 2.5,
      size: [50, 90, 80],
      up: 80,
      life: 2.6,
      count: 3,
      around: 100,
      speed: 12,
    },
  ],
  ancienteyeglow: [glow([1, 0.85, 0.5], 0.3, 7)],
  ancienteyeglowlore: [glow([0.5, 0.9, 1], 0.3, 7)],
  aol_stand: [
    glow([0.1, 0.72, 1], 0.2, 110),
    glow([0.5, 0.95, 1], 0.6, 16, 0, { picture: bright }),
  ],
  tol_upgrade_hands: [
    glow([0.12, 1, 0.62], 0.16, 60),
    {
      ...drifting,
      color: [0.25, 1, 0.7],
      alpha: 1.5,
      size: [24, 44, 36],
      life: 2.4,
      count: 3,
      around: 40,
      speed: 14,
    },
    sparks([0.4, 1, 0.9], 2, 90, { size: 5 }),
  ],
  tol_upgrade2_hands: [
    glow([1, 0.7, 0.2], 0.16, 60),
    {
      ...drifting,
      color: [1, 0.75, 0.3],
      alpha: 1.5,
      size: [24, 44, 36],
      life: 2.4,
      count: 3,
      around: 40,
      speed: 14,
    },
    sparks([1, 0.85, 0.45], 2, 90, { size: 5 }),
  ],
  treeofages: [sparks([0.4, 1, 0.9], 5, 260, { size: 5 })],
  treeofeternity: [sparks([1, 0.85, 0.45], 5, 260, { size: 5 })],
  sacrificialpit_fire: [
    glow([0.35, 1, 0.25], 0.13, 130),
    glow([0.2, 1, 0.3], 0.45, 38),
    glow([0.7, 1, 0.85], 0.8, 24, 0, { picture: bright }),
    {
      ...curling,
      color: [0.45, 1, 0.55],
      alpha: 5,
      size: [14, 28, 26],
      life: 1.4,
      count: 5,
      around: 18,
      speed: 40,
    },
    sparks([0.7, 1, 0.75], 2, 40, { size: 4, speed: 40 }),
  ],
  sacrificialpit_center: [glow([1, 0.6, 0.15], 0.08, 120, 4, { flat: true })],
  undeadcrypt_glow: [
    glow([1, 0.72, 0.62], 0.14, 105, 0, { over: 120 }),
    {
      ...drifting,
      color: [1, 0.75, 0.7],
      alpha: 1.5,
      size: [30, 55, 50],
      life: 3,
      count: 4,
      around: 150,
      speed: 10,
      over: 120,
    },
  ],
};

const things: Record<string, readonly Part[]> = {
  // These show nothing but now and then.
  lightningbolt: [],
  caverndust: [],
  demonstorm: [],
  demonfootprint0: [glow([0.6, 0.85, 0.3], 0.4, 16)],
  demonfootprint1: [glow([0.6, 0.85, 0.3], 0.4, 16)],
  flies: [sparks([0.7, 0.65, 0.55], 9, 110, { size: 7, alpha: 1.2, up: 20, speed: 10 })],
  firetrapup: column(
    [
      [1, 0.8, 0.5],
      [1, 0.5, 0.15],
      [1, 0.12, 0.03],
    ],
    0.8,
  ),
  frosttrapup: column(
    [
      [0.6, 0.88, 1],
      [0.3, 0.58, 1],
      [0.1, 0.2, 1],
    ],
    0.65,
  ),
  energyfield: [sparks([1, 0.6, 1], 9, 560, { size: 14, alpha: 2.5, life: 2.5, speed: 8 })],
  energyfieldwall: wall(380, 2.4),
  forcewall: wall(900, 2.1),
  footswitch: [
    {
      picture: ray,
      color: [0.39, 0.57, 1],
      alpha: 2.2,
      size: 16,
      tall: 190,
      up: -30,
      life: 1.6,
      count: 12,
      around: 112,
    },
    sparks([0.6, 0.7, 1], 8, 140, { size: 9, alpha: 2, speed: 20 }),
  ],
  eyeofsargeras: [
    glow([0.36, 1, 0.48], 2, 134),
    glow([0.4, 1, 0.5], 16, 80, 0, { picture: "Swirl/Tornado2b", life: 1.6 }),
    {
      ...drifting,
      color: [0.45, 1, 0.55],
      alpha: 15,
      size: [26, 44, 36],
      life: 1.8,
      count: 4,
      around: 80,
    },
  ],
  volcano: [
    glow([1, 0.44, 0.17], 0.9, 150, 20, { over: 60 }),
    {
      picture: soft,
      color: [
        [1, 0.72, 0.36],
        [1, 0.44, 0.14],
        [0.9, 0.18, 0.04],
      ],
      alpha: 1.1,
      size: [36, 70, 90],
      life: 1.2,
      count: 8,
      around: 60,
      speed: 90,
      spread: 60,
      over: 60,
    },
    {
      ...embered,
      color: [1, 0.6, 0.2],
      alpha: 3,
      size: [15, 18, 10],
      life: 1.2,
      count: 44,
      around: 60,
      speed: 170,
      spread: 85,
      over: 60,
    },
  ],
  magicrunes: [...rays([0.42, 0.46, 1]), glow([0.35, 0.41, 1], 1.1, 44, 6)],
  ...Object.fromEntries(
    runes.map(([color, light], index) => [
      `glowingrunes${index}`,
      [...rays(color), glow(light, 0.55, 42, 6)],
    ]),
  ),
  holyenergy: [
    glow([1, 0.75, 0.3], 0.08, 150, 60),
    { picture: ray, color: [1, 0.8, 0.35], alpha: 0.16, size: 110, tall: 340, life: 3, count: 2 },
    {
      picture: ray,
      color: [1, 0.8, 0.35],
      alpha: 0.3,
      size: 12,
      tall: 360,
      life: 2,
      count: 4,
      around: 170,
    },
    sparks([1, 0.7, 0.3], 7, 200, { size: 5, speed: 60, life: 2 }),
  ],
  doodadfissurefx: [
    glow([0.52, 1, 0.12], 0.3, 62, 30, { over: 30 }),
    {
      ...drifting,
      color: [0.65, 1, 0.3],
      alpha: 7,
      size: [24, 44, 36],
      up: 20,
      life: 2,
      count: 6,
      around: 46,
      speed: 30,
      over: 30,
    },
  ],
  itemgold: [
    ...shine([1, 0.62, 0], 0.45, 124, 4),
    glow([0.3, 1, 0.5], 0.2, 140, 4, { picture: bright, beneath: true }),
  ],
  itembookglow: shine([1, 0.75, 0.22], 0.4, 153, 20),
  runicobject: [
    glow([0.46, 0.18, 1], 0.9, 74, 19, { count: 3 }),
    glow([1, 0.95, 0.7], 0.6, 52, 15),
  ],
};

/** The colours of Reforged's largest fires, paler than `embers`. */
const paler: readonly [Color, Color, Color] = [
  [1, 0.49, 0.23],
  [1, 0.38, 0.15],
  [0.88, 0.16, 0.06],
];

/** What only Reforged's models have, or have otherwise. */
const reforged: Record<string, readonly Part[]> = {
  fire_brazier: torch([1, 0.5, 0.2], [1, 0.58, 0.2], [1, 0.7, 0.35], 0.8),
  fire_brazier_green: torch([0.5, 1, 0.5], [0.6, 1, 0.58], [0.75, 1, 0.75], 0.5),
  fire_brazier_purple: torch([0.8, 0.42, 1], [0.85, 0.47, 1], [0.95, 0.65, 1], 0.7),
  building_fire_large: blaze(paler, { size: 0.75, strength: 0.9 }),
  building_fire_medium: blaze(paler, { size: 0.6, strength: 0.4, up: 14, embers: 4 }),
  building_fire_small: blaze(paler, { size: 0.4, strength: 0.6, embers: 4 }),
  firerocksmall: blaze(paler, { size: 0.65, strength: 0.6, up: 10, embers: 6 }),
  firepit: blaze(paler, { size: 0.55, strength: 0.9, up: 8, embers: 3 }),
  brazier: blaze(paler, { size: 1.2, strength: 1.2, embers: 6 }),
  townburningfireemitter: [
    smoke([0.72, 0.45, 0.23], 0.65, 95, 170, { up: 100, count: 6, over: 87 }),
    ...blaze(paler, { size: 1.45, strength: 1 }),
  ],
  townburningfireemitterblue: [
    smoke([0.4, 0.62, 0.7], 0.5, 95, 170, { up: 100, count: 6, over: 87 }),
    ...blaze(
      [
        [0.25, 0.9, 0.95],
        [0.16, 0.78, 0.82],
        [0.08, 0.45, 0.5],
      ],
      { size: 1.45, strength: 0.6 },
    ),
  ],
  farm_smoke: [smoke([0.55, 0.52, 0.5], 0.3, 22, 60)],
  warwagon_idle: [smoke([0.4, 0.25, 0.15], 0.35, 16, 36)],
  darksmokeranger: [smoke([0.06, 0.02, 0.02], 0.35, 60, 30, { count: 5, around: 60 })],
  hero_glow: [
    glow(white, 0.2, 174, 6, { ...team, flat: true }),
    glow(white, 0.07, 110, 6, { ...team, flat: true }),
  ],
  // The mist over its head, and the foam at its foot.
  waterelemental: [
    {
      ...drifting,
      color: [0.5, 0.85, 1],
      alpha: 8,
      size: [20, 36, 30],
      life: 1.6,
      count: 4,
      around: 24,
      speed: 40,
      over: 30,
    },
    glow([0.5, 0.87, 1], 2.2, 60, -130, { over: 120 }),
    {
      ...curling,
      color: [0.7, 0.95, 1],
      alpha: 16,
      size: [18, 32, 28],
      up: -136,
      life: 1.2,
      count: 5,
      around: 50,
      speed: 10,
      over: 120,
    },
  ],
  bansheewraith: units.banshee ?? [],
  humantower_arcane_stand: beacon,
  doomguardweapon: blade([0.76, 1, 0.2], 0.9),
  dg_sword: blade([0.76, 1, 0.2], 0.9),
  frostwyrm: [],
  netherdragonglow: [
    glow([0.41, 0.36, 1], 1.4, 110, 0, { over: 60 }),
    {
      ...drifting,
      color: [0.45, 0.35, 1],
      alpha: 10,
      size: [50, 90, 70],
      life: 2,
      count: 4,
      around: 80,
      over: 60,
    },
  ],
  revenantfrost: haunted([0.39, 0.69, 1], 55, 1.25),
  revenanttides: haunted([0.35, 1, 0.72], 55, 1.25),
  revenantlightning: haunted([0.25, 0.57, 1], 55),
  revenantseas: haunted([0.87, 1, 0.32], 55, 1.25),
  revenantdepths: haunted([0.33, 1, 0.76], 80, 3),
  revenantice: haunted([0.45, 0.72, 1], 80, 1.9),
  revenantdeath: haunted([0.65, 1, 0.15], 80, 0.5),
  revenantdeeplord: haunted([0.3, 1, 0.97], 80, 2),
  waygate: [
    glow([0.9, 1, 0.35], 0.9, 92, 0, { flat: true }),
    glow([0.92, 1, 0.4], 6, 86, 0, { flat: true, picture: "Swirl/Tornado2b" }),
    {
      picture: ray,
      color: [0.85, 1, 0.3],
      alpha: 0.9,
      size: 9,
      tall: 320,
      life: 1.6,
      count: 9,
      around: 120,
    },
  ],
  necropolis_splash: [glow([0.4, 1, 0.2], 3, 44, 8, { over: 20 })],
  itembookglow: shine([1, 0.8, 0.3], 0.4, 153, 20, 0.32),
  frost: [smoke([1.4, 1.6, 1.9], 0.04, 40, 20)],
  hauntedmine_glow: [glow([1, 0.3, 0.1], 0.15, 60, 0, { over: 60 })],
};

const known = { ...fires, ...smokes, ...fountains, ...units, ...buildings, ...things };
const parts = new Map(Object.entries(known));
const reforgedParts = new Map(Object.entries({ ...known, ...reforged }));

/** What an effect gives off, by its file's name in small letters; null for one that is not known. */
export function partsOf(name: string, mode: GraphicsMode): readonly Part[] | null {
  return (mode === "hd" ? reforgedParts : parts).get(name) ?? null;
}
