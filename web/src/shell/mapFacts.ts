import type { MapInfo } from "../bridge/index.ts";
import { type Fact, t } from "../controls/index.ts";
import { tablesOf, titleOf } from "./names.ts";

/** What the editor knows of a map from its own files. */
export function mapFacts(info: MapInfo): Fact[] {
  const { options, path } = info;
  return [
    { name: t("mapFacts.name"), value: titleOf(info) },
    { name: t("mapFacts.path"), value: path, mono: true },
    { name: t("mapFacts.kind"), value: kindOf(info) },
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
