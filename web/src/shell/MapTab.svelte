<script lang="ts">
/** What the editor knows of the open map. */
import type { MapInfo } from "../bridge/index.ts";
import { t } from "../controls/index.ts";
import { tablesOf, titleOf } from "./names.ts";
import Row from "./Row.svelte";
import type { EditorShell } from "./shell.svelte.ts";

let { shell }: { shell: EditorShell } = $props();

const info = $derived(shell.map?.info);

function kindOf({ archive, expansion }: MapInfo): string {
  const kind = archive ? t("settings.map.archive") : t("settings.map.folder");
  if (expansion === null) return kind;
  return expansion ? t("settings.map.expansion", { kind }) : t("settings.map.roc", { kind });
}
</script>

{#if info}
  {@const { options, problems } = info}
  <Row label={t("settings.map.name")} value={titleOf(info)} />
  <Row label={t("settings.map.path")} value={info.path} mono />
  <Row label={t("settings.map.kind")} value={kindOf(info)} />
  {#if options}
    <Row label={t("settings.map.dataSet")} value={options.dataSet} />
    <Row label={t("settings.map.dataVersion")} value={options.dataVersion} />
    <Row
      label={t("settings.map.gameValues")}
      value={t("settings.map.gameValuesFrom", { tables: tablesOf(options.values) })}
    />
    <Row
      label={t("settings.map.gameObjects")}
      value={t("settings.map.gameObjectsIn", { tables: tablesOf(options.objects) })}
    />
  {:else}
    <Row label={t("settings.map.gameData")} value={t("settings.map.gameDataUnknown")} />
  {/if}
  {#each shell.facts as { name, value } (name)}
    <Row label={name} {value} />
  {/each}
  {#if problems.length > 0}
    <Row
      label={t("settings.map.problems")}
      value={t("settings.map.problemsCount", { count: problems.length })}
    />
  {/if}
{:else}
  <p class="m-0 text-faint">{t("settings.map.none")}</p>
{/if}
