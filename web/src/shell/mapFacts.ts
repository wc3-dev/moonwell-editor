import type { MapInfo } from "../bridge/index.ts";
import { type Fact, type OpenMap, t } from "../controls/index.ts";
import { tablesOf, titleOf } from "./names.ts";

/** What the editor knows of a map from its own files, as they are now. */
export function mapFacts(map: Pick<OpenMap, "info" | "state">): Fact[] {
  const { info, state } = map;
  const { options } = state;
  return [
    { name: t("mapFacts.name"), value: titleOf(map) },
    { name: t("mapFacts.path"), value: info.path, mono: true },
    { name: t("mapFacts.kind"), value: kindOf(info) },
    ...(info.campaign ? [{ name: t("mapFacts.campaign"), value: info.campaign, mono: true }] : []),
    ...(options
      ? [
          { name: t("mapFacts.dataSet"), value: options.dataSet },
          { name: t("mapFacts.dataVersion"), value: options.dataVersion },
          {
            name: t("mapFacts.gameValues"),
            value: t("mapFacts.gameValuesFrom", { tables: tablesOf(options.values) }),
          },
          {
            name: t("mapFacts.gameObjects"),
            value: t("mapFacts.gameObjectsIn", { tables: tablesOf(options.objects) }),
          },
        ]
      : [{ name: t("mapFacts.gameData"), value: t("mapFacts.gameDataUnknown") }]),
  ];
}

function kindOf({ archive, expansion }: MapInfo): string {
  const kind = archive ? t("mapFacts.archive") : t("mapFacts.folder");
  if (expansion === null) return kind;
  return expansion ? t("mapFacts.expansion", { kind }) : t("mapFacts.roc", { kind });
}
