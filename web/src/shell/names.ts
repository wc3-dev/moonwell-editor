import { type OpenMap, t, withoutColors } from "../controls/index.ts";

/** A map's name without the game's colour codes (`|cffffcc00 … |r`), or its folder's or file's when it has none. */
export function titleOf({ info, state }: Pick<OpenMap, "info" | "state">): string {
  return withoutColors(state.title ?? "").trim() || info.name;
}

/** A map's folder or archive by its path: its name, and the folder it is in. */
export function placeOf(path: string): { name: string; folder: string } {
  const [, before = "", name = path] = /^(.*[\\/])?([^\\/]+)[\\/]*$/.exec(path) ?? [];
  // A drive's own folder keeps its slash: D:\ and not D:.
  return { name, folder: /^[^\\/]*:[\\/]$/.test(before) ? before : before.slice(0, -1) };
}

/** Whether a path is a campaign's, by its extension. */
export const isCampaign = (path: string): boolean => /\.w3n$/i.test(path);

/** Whether a path is that of a map in a campaign: it goes on from the campaign's. */
export const isInCampaign = (path: string, campaign: string): boolean =>
  path.toLowerCase().startsWith(`${campaign.toLowerCase()}\\`);

/** What a sentence calls a set of the game's tables. */
export function tablesOf(name: string): string {
  return name === "base" ? t("settings.tables.base") : name;
}
