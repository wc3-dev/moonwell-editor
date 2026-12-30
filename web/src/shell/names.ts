import type { MapInfo } from "../bridge/index.ts";
import { t } from "../controls/index.ts";

/** A map's name without the game's colour codes (`|cffffcc00 … |r`), or its folder's or file's when it has none. */
export function titleOf({ title, name }: MapInfo): string {
  return (title ?? "").replace(/\|c[0-9a-f]{8}|\|r/gi, "").trim() || name;
}

/** A map's folder or archive by its path: its name, and the folder it is in. */
export function placeOf(path: string): { name: string; folder: string } {
  const [, before = "", name = path] = /^(.*[\\/])?([^\\/]+)[\\/]*$/.exec(path) ?? [];
  // A drive's own folder keeps its slash: D:\ and not D:.
  return { name, folder: /^[^\\/]*:[\\/]$/.test(before) ? before : before.slice(0, -1) };
}

/** What a sentence calls a set of the game's tables. */
export function tablesOf(name: string): string {
  return name === "base" ? t("settings.tables.base") : name;
}
