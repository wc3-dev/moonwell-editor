import { type GraphicsMode, settingsRules } from "../bridge/index.ts";
import { playerColors, t } from "../controls/index.ts";
import { codeThemeWith } from "./codeThemes/codeThemes.ts";
import { EditedFile } from "./editedFile.svelte.ts";
import type { Problem } from "./jsonc.ts";
import { defaultTheme } from "./themes/shipped.ts";

type Setting<Value> = {
  /** Its key in `settings.json`, which is a public name. */
  key: string;
  /** What it is when the file does not say. It is not written to the file. */
  fallback: Value;
  /** What a value in the file stands for; undefined for one that cannot be used. */
  read: (value: unknown) => Value | undefined;
};

const setting = <Value>(
  key: string,
  fallback: Value,
  read: (value: unknown) => Value | undefined,
): Setting<Value> => ({ key, fallback, read });

const flag = (value: unknown) => (typeof value === "boolean" ? value : undefined);
const text = (value: unknown) => (typeof value === "string" && value !== "" ? value : undefined);
const oneOf =
  <Value>(all: readonly Value[]) =>
  (value: unknown) =>
    all.find((each) => each === value);

/** The graphics modes with World Editor's names, in its order. */
export const graphicsModes: { of: GraphicsMode; name: string }[] = [
  { of: "sd", name: t("graphics.sd") },
  { of: "hd", name: t("graphics.hd") },
  { of: "de", name: t("graphics.de") },
];

/** How fine the textures of the map are, which are most of what it takes of the graphics card's memory. */
export type TextureQuality = "high" | "medium" | "low";

export const textureQualities: { of: TextureQuality; name: string }[] = [
  { of: "high", name: t("textureQuality.high") },
  { of: "medium", name: t("textureQuality.medium") },
  { of: "low", name: t("textureQuality.low") },
];

/** What the user moves the camera over the map with (mdlsvensson, 2026-12-24). */
export type CameraControls = "mouse" | "touchpad";

export const cameraControls: { of: CameraControls; name: string; does: string }[] = [
  { of: "mouse", name: t("camera.mouse"), does: t("camera.mouse.does") },
  { of: "touchpad", name: t("camera.touchpad"), does: t("camera.touchpad.does") },
];

const table = {
  /** The theme, by its id. */
  theme: setting<string>("appearance.theme", defaultTheme, text),
  /** The theme scripts are drawn in, by its id; null for the usual one (mdlsvensson, 2026-10-31). */
  codeTheme: setting<string | null>("appearance.codeTheme", null, (value) =>
    value === null ? null : codeThemeWith(text(value) ?? "")?.id,
  ),
  /** The size of the whole page, in percent. */
  scale: setting<number>(
    settingsRules.scale,
    settingsRules.defaultScale,
    oneOf(settingsRules.scales),
  ),
  /** The Warcraft III folder; null for the install found. */
  gameFolder: setting<string | null>(settingsRules.gameFolder, null, (value) =>
    value === null ? null : text(value),
  ),
  /** The mode the page shows the map, icons and values in (mdlsvensson, 2026-10-27). */
  graphicsMode: setting<GraphicsMode>(
    settingsRules.graphicsMode,
    settingsRules.defaultGraphicsMode as GraphicsMode,
    oneOf(["sd", "hd", "de"]),
  ),
  textureQuality: setting<TextureQuality>(
    "terrain.textureQuality",
    "high",
    oneOf(["high", "medium", "low"]),
  ),
  cameraControls: setting<CameraControls>(
    "terrain.cameraControls",
    "mouse",
    oneOf(["mouse", "touchpad"]),
  ),
  /** Whether the round brush is World Editor's, and not a true circle (mdlsvensson, 2026-12-27). */
  worldEditorCircle: setting<boolean>("terrain.worldEditorCircle", false, flag),
  /** Whether the map says how many frames a second it is drawn. */
  fpsCounter: setting<boolean>("terrain.fpsCounter", false, flag),
  /** Whose colour a model shows in where no player owns it, by the colour's id (mdlsvensson, 2026-10-29). */
  teamColor: setting<string>("objects.teamColor", "red", oneOf(playerColors.map(({ id }) => id))),
  /** Whether the objects World Editor does not show are listed. */
  showHidden: setting<boolean>("objects.showHidden", false, flag),
  /** Whether to ask before unsaved changes are lost or an object is deleted; off asks nothing (mdlsvensson, 2026-10-29). */
  confirm: setting<boolean>("editor.confirm", true, flag),
  /** Whether the alpha notice opens at start: only the settings turn it off (mdlsvensson, 2026-10-28). */
  alphaNotice: setting<boolean>("editor.alphaNotice", true, flag),
  /** Whether the last map opens at start (mdlsvensson, 2026-11-03). The core reads it. */
  reopenLastMap: setting<boolean>(settingsRules.reopenLastMap, false, flag),
  /** Whether GitHub is asked for a newer version of the editor. The core asks, and reads it. */
  checkForUpdates: setting<boolean>(settingsRules.checkForUpdates, true, flag),
  /** The shell a new terminal runs, by its id; null for the first one found (mdlsvensson, 2026-11-01). */
  terminalShell: setting<string | null>("terminal.shell", null, (value) =>
    value === null ? null : text(value),
  ),
};

export type Settings = {
  [Name in keyof typeof table]: (typeof table)[Name] extends Setting<infer Value> ? Value : never;
};

export const settingsFile = new EditedFile("settings.json");

/** Every key of the settings with its default, for the test of the schema. */
export const settingsDefaults = Object.fromEntries(
  Object.values(table).map(({ key, fallback }) => [key, fallback]),
);

/**
 * The user's settings (mdlsvensson, 2026-10-27), as `settings.json` has them. To set one edits the file. A key the page
 * does not know is another version's, and stays as it is.
 */
export const settings = {} as Settings;

for (const [name, { key, fallback, read }] of Object.entries(table) as [
  string,
  Setting<unknown>,
][]) {
  const value = $derived.by(() => {
    const written = settingsFile.values[key];
    const used = written === undefined ? undefined : read(written);
    return used === undefined ? fallback : used;
  });
  Object.defineProperty(settings, name, {
    enumerable: true,
    get: () => value,
    set: (next) => settingsFile.change({ [key]: next === fallback ? undefined : next }),
  });
}

/** Whether a setting has its default only because the value in the file cannot be used. */
export function standsIn(name: keyof Settings): boolean {
  const { key, read } = table[name];
  const written = settingsFile.values[key];
  return written !== undefined && read(written) === undefined;
}

/** What is wrong with `settings.json`: why it cannot be read, else each value that cannot be used. */
export function settingsProblems(): Problem[] {
  const { broken } = settingsFile;
  if (broken) return [broken];
  return (Object.keys(table) as (keyof Settings)[])
    .filter(standsIn)
    .map((name) => table[name].key)
    .map((key) => ({ code: "badValue", key, line: settingsFile.lineOf(key) }));
}
