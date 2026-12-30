import { type TextKey, t } from "../controls/index.ts";
import type { Problem } from "../settings/index.ts";

/** Puts what is wrong with a file in a sentence, after the line it is on. */
const sentences =
  (texts: Partial<Record<Problem["code"], TextKey>>) =>
  ({ code, key = "", line }: Problem): string => {
    const found = texts[code];
    const text = found ? t(found, { key }) : code;
    return line === undefined ? text : t("settings.problem.at", { line, text });
  };

export const ofSettings = sentences({
  badValue: "settings.problem.badValue",
  notJson: "settings.problem.notJson",
  unreadable: "settings.problem.unreadable",
});

export const ofHotkeys = sentences({
  badValue: "hotkeys.problem.badValue",
  notJson: "hotkeys.problem.notJson",
  unknownKey: "hotkeys.problem.unknownKey",
  unreadable: "hotkeys.problem.unreadable",
});

export const ofTheme = sentences({
  badColor: "theme.problem.badColor",
  badRequiredColor: "theme.problem.badRequiredColor",
  badType: "theme.problem.badType",
  missing: "theme.problem.missing",
  noName: "theme.problem.noName",
  notJson: "theme.problem.notJson",
  unknownKey: "theme.problem.unknownKey",
  unreadable: "theme.problem.unreadable",
});
